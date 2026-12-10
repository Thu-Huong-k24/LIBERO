using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Notifications;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace LIBERO.Api.Tests.Notifications;

/// <summary>BE-008 (bản log/no-op) và D-29 (bản ghi vào outbox): xếp email vào hàng đợi, không làm hỏng giao dịch nghiệp vụ.</summary>
[Collection(PostgresFixture.CollectionName)]
public class EmailSenderTests(PostgresFixture postgres) : IAsyncLifetime
{
    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private static EmailMessage Mail(string? dedupe = null, int? userId = null, string body = "Mã OTP của bạn là 123456.")
        => new("doc.gia@example.com", "Mã xác thực LIBERO", body, userId, dedupe);

    // ---------- Bản log/no-op ----------

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception));
    }

    [Fact]
    public async Task BR_11_LoggingSender_AcceptsAndLogsWithoutBodyOrFullAddress()
    {
        var logger = new CapturingLogger<LoggingEmailSender>();
        var sender = new LoggingEmailSender(logger);

        var accepted = await sender.QueueAsync(Mail(dedupe: "loan-due:TX-1:2026-12-10", body: "Mã OTP của bạn là 654321."));

        Assert.True(accepted);
        var line = Assert.Single(logger.Lines);
        Assert.DoesNotContain("654321", line);            // nội dung (có thể là OTP) không được vào log
        Assert.DoesNotContain("doc.gia@example.com", line); // địa chỉ bị che
        Assert.Contains("d***@example.com", line);
        Assert.Contains("Mã xác thực LIBERO", line);
        Assert.Contains("loan-due:TX-1:2026-12-10", line);
    }

    [Fact]
    public async Task BR_11_LoggingSender_DoesNotTouchTheDatabase()
    {
        await using var db = NewDb();
        await new LoggingEmailSender(new CapturingLogger<LoggingEmailSender>()).QueueAsync(Mail());

        await using var read = NewDb();
        Assert.Empty(await read.EmailOutbox.ToListAsync());
    }

    [Theory]
    [InlineData("a@b.com", "a***@b.com")]
    [InlineData("nguyen.van.a@thuvien.edu.vn", "n***@thuvien.edu.vn")]
    public async Task BR_11_LoggingSender_MasksLocalPart(string address, string expected)
    {
        var logger = new CapturingLogger<LoggingEmailSender>();
        await new LoggingEmailSender(logger).QueueAsync(Mail() with { To = address });

        var line = Assert.Single(logger.Lines);
        Assert.Contains(expected, line);
        Assert.DoesNotContain(address, line);
    }

    // ---------- Kiểm tra email (dùng chung hai bản) ----------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("khong-phai-email")]
    [InlineData("a@")]
    [InlineData("Tên <a@b.com>")]                        // chỉ nhận địa chỉ trần, không nhận dạng "Tên <địa chỉ>"
    [InlineData("a@b.com, c@d.com")]
    public async Task BR_11_InvalidRecipient_IsRejected(string to)
        => await Assert.ThrowsAsync<ArgumentException>(() =>
            new LoggingEmailSender(new CapturingLogger<LoggingEmailSender>()).QueueAsync(Mail() with { To = to }));

    [Fact]
    public async Task BR_11_InvalidFields_AreRejected()
    {
        var sender = new LoggingEmailSender(new CapturingLogger<LoggingEmailSender>());
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { Subject = "" }));
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { Subject = new string('s', 201) }));
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { Subject = "Dòng 1\r\nBcc: ke-xau@x.com" })); // chèn header
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { Body = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { DedupeKey = "" }));
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { DedupeKey = new string('k', 101) }));
        await Assert.ThrowsAsync<ArgumentException>(() => sender.QueueAsync(Mail() with { UserId = 0 }));
        Assert.True(await sender.QueueAsync(Mail() with { Subject = new string('s', 200), DedupeKey = new string('k', 100) }));
    }

    // ---------- Outbox ----------

    [Fact]
    public async Task BR_11_Outbox_QueuesPendingRowWithBodyInsideTransaction()
    {
        await using var db = NewDb();
        var reader = await Seed.AddUserAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();

        var accepted = await new OutboxEmailSender(db).QueueAsync(Mail("k1", (int)reader.UserId));
        await tx.CommitAsync();

        Assert.True(accepted);
        await using var read = NewDb();
        var row = await read.EmailOutbox.SingleAsync();
        Assert.Equal(EmailStatus.Pending, row.Status);
        Assert.Equal(reader.UserId, row.UserId);
        Assert.Equal("doc.gia@example.com", row.ToAddress);
        Assert.Equal("Mã xác thực LIBERO", row.Subject);
        Assert.Equal("Mã OTP của bạn là 123456.", row.Body);
        Assert.Equal("k1", row.DedupeKey);
        Assert.Equal(0, row.Attempts);
        Assert.Null(row.SentAt);
        Assert.True(row.NextAttemptAt <= DateTimeOffset.UtcNow.AddSeconds(5)); // đến hạn gửi ngay
    }

    [Fact]
    public async Task BR_11_Outbox_WithoutUserOrDedupeKey_IsAccepted_AndNeverDeduplicated()
    {
        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        var sender = new OutboxEmailSender(db);

        Assert.True(await sender.QueueAsync(Mail()));
        Assert.True(await sender.QueueAsync(Mail())); // không có khóa thì không bị coi là trùng
        await tx.CommitAsync();

        await using var read = NewDb();
        var rows = await read.EmailOutbox.ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Null(r.UserId));
    }

    [Fact]
    public async Task BR_11_Outbox_DuplicateDedupeKey_ReturnsFalseAndKeepsTransactionUsable()
    {
        await using var db = NewDb();
        var reader = await Seed.AddUserAsync(db);
        await using var tx = await db.Database.BeginTransactionAsync();
        var sender = new OutboxEmailSender(db);

        Assert.True(await sender.QueueAsync(Mail("loan-due:TX-1:2026-12-10", (int)reader.UserId)));
        Assert.False(await sender.QueueAsync(Mail("loan-due:TX-1:2026-12-10", (int)reader.UserId)));

        // Giao dịch nghiệp vụ không bị hỏng bởi lần trùng: vẫn ghi thêm và commit được.
        db.Notifications.Add(new Notification
        {
            UserId = reader.UserId, NotificationType = LIBERO.Contracts.Notifications.NotificationType.Info, Title = "T", Message = "M"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        await using var read = NewDb();
        Assert.Single(await read.EmailOutbox.ToListAsync());
        Assert.Single(await read.Notifications.ToListAsync());
    }

    [Fact]
    public async Task BR_11_Outbox_DedupeKeyAlreadyInDbFromEarlierRun_IsSkipped()
    {
        await using (var first = NewDb())
        {
            await using var tx = await first.Database.BeginTransactionAsync();
            Assert.True(await new OutboxEmailSender(first).QueueAsync(Mail("same-key")));
            await tx.CommitAsync();
        }

        await using var second = NewDb();
        await using var tx2 = await second.Database.BeginTransactionAsync();
        Assert.False(await new OutboxEmailSender(second).QueueAsync(Mail("same-key")));
        await tx2.CommitAsync();

        await using var read = NewDb();
        Assert.Single(await read.EmailOutbox.ToListAsync());
    }

    [Fact]
    public async Task BR_11_Outbox_RolledBackWithBusinessTransaction_LeavesNoEmail()
    {
        await using var db = NewDb();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            Assert.True(await new OutboxEmailSender(db).QueueAsync(Mail("rolled-back")));
            await tx.RollbackAsync();
        }

        await using var read = NewDb();
        Assert.Empty(await read.EmailOutbox.ToListAsync());

        // Khóa của lần rollback không bị "giữ chỗ": gửi lại cùng khóa thành công.
        await using var again = NewDb();
        await using var tx2 = await again.Database.BeginTransactionAsync();
        Assert.True(await new OutboxEmailSender(again).QueueAsync(Mail("rolled-back")));
        await tx2.CommitAsync();
    }

    [Fact]
    public async Task BR_11_Outbox_OutsideTransaction_IsRejectedAndWritesNothing()
    {
        await using var db = NewDb();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new OutboxEmailSender(db).QueueAsync(Mail()));

        await using var read = NewDb();
        Assert.Empty(await read.EmailOutbox.ToListAsync());
    }

    [Fact]
    public async Task BR_11_Outbox_ConcurrentSameDedupeKey_ExactlyOneRowAndNoException()
    {
        // Hai giao dịch cùng xếp một khóa: ON CONFLICT DO NOTHING chờ giao dịch đầu; đúng một dòng, không có vi phạm unique nào ném ra.
        var results = await Concurrent.RunTogetherAsync(
            () => QueueInOwnTransactionAsync("race"),
            () => QueueInOwnTransactionAsync("race"),
            () => QueueInOwnTransactionAsync("race"));

        Assert.Equal(1, results.Count(r => r));
        await using var read = NewDb();
        Assert.Single(await read.EmailOutbox.ToListAsync());
    }

    private async Task<bool> QueueInOwnTransactionAsync(string key)
    {
        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        var accepted = await new OutboxEmailSender(db).QueueAsync(Mail(key));
        await tx.CommitAsync();
        return accepted;
    }

    [Fact]
    public async Task BR_11_Outbox_UnknownUser_FailsOnForeignKey()
    {
        await using var db = NewDb();
        await using var tx = await db.Database.BeginTransactionAsync();
        await Assert.ThrowsAsync<PostgresException>(() => new OutboxEmailSender(db).QueueAsync(Mail("fk", userId: 999_999)));
    }

    [Fact]
    public async Task BR_11_D_29_DefaultRegistration_IsTheOutboxSender()
    {
        // BE-009: đã có worker gửi email_outbox nên mặc định chuyển từ bản chỉ ghi log sang outbox (D-29).
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => NewDb());
        services.AddLiberoNotifications();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        Assert.IsType<OutboxEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
        Assert.IsType<NotificationService>(scope.ServiceProvider.GetRequiredService<INotificationService>());
    }
}
