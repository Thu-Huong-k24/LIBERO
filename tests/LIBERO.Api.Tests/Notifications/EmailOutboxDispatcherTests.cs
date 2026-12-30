using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>
/// BE-009: worker gửi <c>email_outbox</c> trên PostgreSQL thật với SMTP là Mailpit (D-29, BR-11, FR-NTF-03, NFR-05, UC-15 [A1]).
/// Gọi trực tiếp <see cref="EmailOutboxDispatcher"/> (worker nền tắt trong test).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class EmailOutboxDispatcherTests(PostgresFixture postgres, MailpitFixture mailpit) : IAsyncLifetime, IClassFixture<MailpitFixture>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task FR_NTF_03_D_29_Dispatch_SendsPendingEmail_MarksSent_AndClearsBody()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var to = Recipient();
        var id = await QueueAsync(to, "Mã OTP của bạn là 123456");

        var result = await DispatchAsync();

        Assert.Equal(new OutboxDispatchResult(1, 0, 0, false), result);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Sent, row.Status);
        Assert.NotNull(row.SentAt);
        Assert.Equal(1, row.Attempts);
        Assert.Null(row.Body); // không giữ lại OTP sau khi gửi
        Assert.Null(row.LastError);
        Assert.Single(await mailpit.FindByRecipientAsync(to));
    }

    [Fact]
    public async Task BR_11_Dispatch_WithAppPassword_DecryptsAndAuthenticates()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp, appPassword: "abcd efgh ijkl mnop");
        var to = Recipient();
        await QueueAsync(to);

        var result = await DispatchAsync();

        Assert.Equal(1, result.Sent);
        Assert.Single(await mailpit.FindByRecipientAsync(to));
    }

    [Fact]
    public async Task D_29_Dispatch_SmtpNotConfigured_SkipsWithoutSpendingAttempts()
    {
        var id = await QueueAsync(Recipient());

        var result = await DispatchAsync();

        Assert.True(result.NotConfigured);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Pending, row.Status);
        Assert.Equal(0, row.Attempts);
        Assert.NotNull(row.Body);
    }

    [Fact]
    public async Task NFR_05_Dispatch_StoredPasswordUndecryptable_SkipsWithoutSpendingAttempts()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            db.SystemConfigs.Add(new SystemConfig { ConfigKey = SystemConfigKeys.SmtpPasswordEncrypted, ConfigValue = "\"v1:hong\"", IsSecret = true });
            await db.SaveChangesAsync();
        }
        var id = await QueueAsync(Recipient());

        Assert.True((await DispatchAsync()).NotConfigured);
        Assert.Equal(0, (await RowAsync(id)).Attempts);
    }

    [Fact]
    public async Task D_29_Dispatch_SmtpDown_SchedulesRetry_WithBackoff_AndKeepsBody()
    {
        await ConfigureSmtpAsync("127.0.0.1", ClosedPort());
        var id = await QueueAsync(Recipient());
        var before = DateTimeOffset.UtcNow;

        var result = await DispatchAsync();

        Assert.Equal(new OutboxDispatchResult(0, 1, 0, false), result);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Pending, row.Status);
        Assert.Equal(1, row.Attempts);
        Assert.NotNull(row.LastError);
        Assert.NotNull(row.Body);
        Assert.InRange(row.NextAttemptAt, before + EmailOutboxDispatcher.Backoff[0] - TimeSpan.FromSeconds(1), DateTimeOffset.UtcNow + EmailOutboxDispatcher.Backoff[0]);

        // Chưa tới hạn thì lượt sau không đụng tới.
        Assert.Equal(new OutboxDispatchResult(0, 0, 0, false), await DispatchAsync());
        Assert.Equal(1, (await RowAsync(id)).Attempts);
    }

    [Fact]
    public async Task UC_15_A1_Dispatch_LastAttemptFails_MarksFailed_ClearsBody_AndNotifiesActiveAdmins()
    {
        await ConfigureSmtpAsync("127.0.0.1", ClosedPort());
        var admin = await AddUserAsync(UserRole.Admin);
        var lockedAdmin = await AddUserAsync(UserRole.Admin, UserStatus.Locked);
        var id = await QueueAsync(Recipient(), attempts: EmailOutboxDispatcher.MaxAttempts - 1);

        var result = await DispatchAsync();

        Assert.Equal(new OutboxDispatchResult(0, 0, 1, false), result);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Failed, row.Status);
        Assert.Equal(EmailOutboxDispatcher.MaxAttempts, row.Attempts);
        Assert.Null(row.Body);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var note = Assert.Single(await db.Notifications.AsNoTracking().ToListAsync());
        Assert.Equal(admin.UserId, note.UserId);
        Assert.NotEqual(lockedAdmin.UserId, note.UserId);
        Assert.Equal(EmailOutboxDispatcher.FailureTitle, note.Title);
        Assert.Equal(NotificationType.Error, note.NotificationType);
        Assert.Equal(NotificationTargets.Config, note.TargetScreen);
        Assert.Equal(NotificationTargets.ConfigSmtp, note.TargetTab);
    }

    [Fact]
    public async Task D_29_Dispatch_InvalidStoredAddress_FailsImmediately_WithoutRetry()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var id = await QueueAsync("khong-phai-email");

        var result = await DispatchAsync();

        Assert.Equal(1, result.Failed);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Failed, row.Status);
        Assert.Equal(1, row.Attempts);
    }

    [Fact]
    public async Task CR_36_Dispatch_MimeKitParseException_MarksFailed_AndContinuesBatch()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var validTo = Recipient();
        const string badTo = "\"hong@example.com";
        var badId = await QueueAsync(badTo);
        var goodId = await QueueAsync(validTo);

        await using var scope = _factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var dispatcher = new EmailOutboxDispatcher(
            sp.GetRequiredService<LIBERO.Api.Data.LiberoDbContext>(),
            sp.GetRequiredService<ISmtpSettingsProvider>(),
            new ThrowParseExceptionForRecipientMailer(badTo),
            sp.GetRequiredService<INotificationService>(),
            TimeProvider.System,
            NullLogger<EmailOutboxDispatcher>.Instance);

        var result = await dispatcher.DispatchDueAsync(10);

        Assert.Equal(new OutboxDispatchResult(1, 0, 1, false), result);
        var badRow = await RowAsync(badId);
        Assert.Equal(EmailStatus.Failed, badRow.Status);
        Assert.Equal(1, badRow.Attempts);
        Assert.Null(badRow.Body);
        var goodRow = await RowAsync(goodId);
        Assert.Equal(EmailStatus.Sent, goodRow.Status);
    }

    private sealed class ThrowParseExceptionForRecipientMailer(string badRecipient) : ISmtpMailer
    {
        public Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken ct = default)
        {
            if (message.To == badRecipient)
                MimeKit.MailboxAddress.Parse(message.To); // ném MimeKit.ParseException (kế thừa FormatException)
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task BR_11_D_29_BusinessTransaction_Succeeds_WhileSmtpDown_ThenEmailIsSentLater()
    {
        // Admin tạo tài khoản có gửi email kích hoạt khi SMTP hỏng: giao dịch vẫn thành công, email nằm chờ trong outbox.
        await ConfigureSmtpAsync("127.0.0.1", ClosedPort());
        var admin = await AddUserAsync(UserRole.Admin);
        var email = Recipient();
        var response = await _factory.CreateClient().AsRole(UserRole.Admin, (int)admin.UserId).PostAsJsonAsync("/api/admin/users", new
        {
            FullName = "Độc Giả Outbox",
            Email = email,
            TemporaryPassword = "Pa55word!",
            Role = "Reader",
            SendActivationEmail = true
        }, Web);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        Assert.Equal(1, (await DispatchAsync()).Retried);
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var row = await db.EmailOutbox.SingleAsync(e => e.ToAddress == email);
            Assert.Equal(EmailStatus.Pending, row.Status);
            row.NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(-1); // giả lập đã tới hạn thử lại
            await db.SaveChangesAsync();
        }

        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        Assert.Equal(1, (await DispatchAsync()).Sent);
        Assert.Single(await mailpit.FindByRecipientAsync(email));
    }

    [Fact]
    public async Task D_29_ConcurrentDispatchers_SendEachEmailExactlyOnce()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var recipients = Enumerable.Range(1, 10).Select(i => $"song-song-{tag}-{i}@example.com").ToList();
        foreach (var to in recipients)
            await QueueAsync(to);

        var results = await Task.WhenAll(DispatchAsync(10), DispatchAsync(10), DispatchAsync(10));

        Assert.Equal(10, results.Sum(r => r.Sent));
        foreach (var to in recipients)
            Assert.Single(await mailpit.FindByRecipientAsync(to));
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.All(await db.EmailOutbox.AsNoTracking().ToListAsync(), e => Assert.Equal(1, e.Attempts));
    }

    // ---------- Review PR-29 ----------

    [Fact]
    public async Task Review_PR29_1_WrongAppPassword_DoesNotSpendAttempts_StopsBatch_AndNotifiesNobody()
    {
        await using var server = new FakeSmtpServer(FakeSmtpServer.Mode.RejectAuth);
        await ConfigureSmtpAsync("127.0.0.1", server.Port, appPassword: "app-password-sai");
        await AddUserAsync(UserRole.Admin);
        var first = await QueueAsync(Recipient());
        var second = await QueueAsync(Recipient(), attempts: EmailOutboxDispatcher.MaxAttempts - 1);

        var result = await DispatchAsync();

        Assert.True(result.NotConfigured);
        Assert.Equal(0, result.Retried + result.Failed);
        foreach (var (id, attempts) in new[] { (first, 0), (second, EmailOutboxDispatcher.MaxAttempts - 1) })
        {
            var row = await RowAsync(id);
            Assert.Equal(EmailStatus.Pending, row.Status);
            Assert.Equal(attempts, row.Attempts);
            Assert.NotNull(row.Body);
        }

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Empty(await db.Notifications.ToListAsync());
    }

    [Fact]
    public async Task Review_PR29_1_SslRequired_ServerWithoutStartTls_DoesNotSpendAttempts()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp, enableSsl: true);
        var id = await QueueAsync(Recipient());

        var result = await DispatchAsync();

        Assert.True(result.NotConfigured);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Pending, row.Status);
        Assert.Equal(0, row.Attempts);
    }

    [Fact]
    public async Task Review_PR29_2_CancelledRightAfterSuccessfulSend_StillMarksSent_SoItIsNotResent()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var id = await QueueAsync(Recipient());
        using var cts = new CancellationTokenSource();
        var mailer = new CancelAfterSendMailer(cts);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var dispatcher = new EmailOutboxDispatcher(
                sp.GetRequiredService<LIBERO.Api.Data.LiberoDbContext>(), sp.GetRequiredService<ISmtpSettingsProvider>(), mailer,
                sp.GetRequiredService<INotificationService>(), TimeProvider.System, NullLogger<EmailOutboxDispatcher>.Instance);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatcher.DispatchDueAsync(5, cts.Token));
        }

        Assert.Equal(1, mailer.Calls);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Sent, row.Status);
        Assert.Null(row.Body);
    }

    [Fact]
    public async Task Review_PR29_RetryAfterEarlierFailure_Succeeds_MarksSent_AndClearsLastError()
    {
        await ConfigureSmtpAsync(mailpit.Host, mailpit.Smtp);
        var to = Recipient();
        var id = await QueueAsync(to, attempts: 2, lastError: "Máy chủ SMTP không phản hồi sau 15 giây.");

        var result = await DispatchAsync();

        Assert.Equal(new OutboxDispatchResult(1, 0, 0, false), result);
        var row = await RowAsync(id);
        Assert.Equal(EmailStatus.Sent, row.Status);
        Assert.Equal(3, row.Attempts);
        Assert.Null(row.LastError);
        Assert.Single(await mailpit.FindByRecipientAsync(to));
    }

    /// <summary>Gửi "thành công" rồi hủy token của worker ngay sau đó, như khi API đang tắt.</summary>
    private sealed class CancelAfterSendMailer(CancellationTokenSource cts) : ISmtpMailer
    {
        public int Calls { get; private set; }

        public Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken ct = default)
        {
            Calls++;
            cts.Cancel();
            return Task.CompletedTask;
        }
    }

    // ---------- Hỗ trợ ----------

    private static string Recipient() => $"outbox.{Guid.NewGuid():N}@example.com";

    private async Task<OutboxDispatchResult> DispatchAsync(int batchSize = 20)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EmailOutboxDispatcher>().DispatchDueAsync(batchSize);
    }

    private async Task ConfigureSmtpAsync(string host, int port, string? appPassword = null, bool enableSsl = false)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        await db.SystemConfigs.Where(c => c.ConfigKey.StartsWith("Smtp")).ExecuteDeleteAsync();
        db.SystemConfigs.AddRange(
            new SystemConfig { ConfigKey = SystemConfigKeys.SmtpHost, ConfigValue = JsonSerializer.Serialize(host) },
            new SystemConfig { ConfigKey = SystemConfigKeys.SmtpPort, ConfigValue = port.ToString() },
            new SystemConfig { ConfigKey = SystemConfigKeys.SmtpSenderEmail, ConfigValue = "\"no-reply@libero.local\"" },
            new SystemConfig { ConfigKey = SystemConfigKeys.SmtpEnableSsl, ConfigValue = enableSsl ? "true" : "false" });
        if (appPassword is not null)
        {
            var protector = new AesGcmSecretProtector(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [AesGcmSecretProtector.ConfigKey] = ApiFactory.TestEncryptionKey }).Build());
            db.SystemConfigs.Add(new SystemConfig
            {
                ConfigKey = SystemConfigKeys.SmtpPasswordEncrypted,
                ConfigValue = JsonSerializer.Serialize(protector.Protect(appPassword, DbSmtpSettingsProvider.PasswordPurpose)),
                IsSecret = true
            });
        }

        await db.SaveChangesAsync();
    }

    private async Task<long> QueueAsync(string to, string body = "Nội dung thử", int attempts = 0, string? lastError = null)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var row = new EmailOutbox { ToAddress = to, Subject = "Thông báo LIBERO", Body = body, Attempts = attempts, LastError = lastError, NextAttemptAt = DateTimeOffset.UtcNow.AddSeconds(-1) };
        db.EmailOutbox.Add(row);
        await db.SaveChangesAsync();
        return row.EmailId;
    }

    private async Task<EmailOutbox> RowAsync(long id)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.EmailId == id);
    }

    private async Task<User> AddUserAsync(UserRole role, UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        user.Status = status;
        if (status == UserStatus.Locked)
        {
            user.LockReason = "Khóa để kiểm thử";
            user.LockedAt = DateTimeOffset.UtcNow;
        }

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static int ClosedPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
