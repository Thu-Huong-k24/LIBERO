using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Security;
using LIBERO.Api.Accounts;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-007 (D-A5): Admin khởi tạo từ biến môi trường <c>LIBERO_BOOTSTRAP_ADMIN_EMAIL/PASSWORD</c>, trên PostgreSQL thật.
/// Quy tắc: thiếu biến thì không có tài khoản mặc định; chỉ tạo khi chưa có Admin nào; mật khẩu ≥ 8 ký tự; không log hay Audit mật khẩu.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AdminBootstrapTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Email = "Admin.Goc@Libero.Local";
    private const string Password = "MatKhauKhoiTao#1";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;

    public async Task InitializeAsync() => _connectionString = await postgres.CreateMigratedDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- Service ----------

    [Fact]
    public async Task D_A5_NoVariables_CreatesNothing_NoDefaultAccount()
    {
        var outcome = await RunAsync(null, null);

        Assert.Equal(BootstrapOutcome.NotConfigured, outcome);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public async Task D_A5_BlankVariables_AreTreatedAsNotConfigured(string email, string password)
    {
        Assert.Equal(BootstrapOutcome.NotConfigured, await RunAsync(email, password));
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_Created_AdminAD0001_Active_EmailLowerCased_BcryptHash()
    {
        var outcome = await RunAsync(Email, Password);

        Assert.Equal(BootstrapOutcome.Created, outcome);
        var admin = Assert.Single(await ReadUsersAsync());
        Assert.Equal("AD0001", admin.UserCode);
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Equal(UserStatus.Active, admin.Status);
        Assert.Equal("admin.goc@libero.local", admin.Email); // BR-26
        Assert.Null(admin.IdentityNumber); // Admin khởi tạo không có CCCD (schema cho phép NULL)
        Assert.Equal(0, admin.FailedLoginCount);
        Assert.NotEqual(Password, admin.PasswordHash);
        Assert.Matches(@"^\$2[aby]\$12\$", admin.PasswordHash); // BCrypt work factor 12
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, admin.PasswordHash));
    }

    [Fact]
    public async Task BR_36_Created_WritesAccountCreatedAudit_BySystem_WithoutPassword()
    {
        await RunAsync(Email, Password);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var row = Assert.Single(await db.AuditLogs.ToListAsync());
        Assert.Equal(AuditActions.AccountCreated, row.Action);
        Assert.Equal("AD0001", row.EntityId);
        Assert.Null(row.UserId); // hệ thống, không có người thực hiện
        Assert.DoesNotContain(Password, row.Details);
        Assert.DoesNotContain(Email, row.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task D_A5_Created_PasswordIsNeverWrittenToLogs()
    {
        var logger = new CollectingLogger<AdminBootstrapper>();

        await RunAsync(Email, Password, logger);

        Assert.NotEmpty(logger.Messages); // có log báo đã tạo
        Assert.DoesNotContain(logger.Messages, m => m.Contains(Password, StringComparison.Ordinal));
    }

    [Fact]
    public async Task D_A5_AdminAlreadyExists_DoesNotCreateNorOverwrite_EvenWithDifferentCredentials()
    {
        await RunAsync(Email, Password);
        var original = Assert.Single(await ReadUsersAsync());

        var outcome = await RunAsync("khac@libero.local", "MatKhauKhac#2");

        Assert.Equal(BootstrapOutcome.AdminAlreadyExists, outcome);
        var after = Assert.Single(await ReadUsersAsync());
        Assert.Equal(original.Email, after.Email);
        Assert.Equal(original.PasswordHash, after.PasswordHash); // không ghi đè mật khẩu Admin hiện có
    }

    [Fact]
    public async Task D_A5_AnyAdminCounts_EvenALockedOneOrOneWithAnotherCode()
    {
        await AddUserAsync(UserRole.Admin, "AD0099", status: UserStatus.Locked);

        var outcome = await RunAsync(Email, Password);

        Assert.Equal(BootstrapOutcome.AdminAlreadyExists, outcome);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_ExistingLibrarianOrReader_DoesNotBlockBootstrap()
    {
        await AddUserAsync(UserRole.Reader, "22520001");
        await AddUserAsync(UserRole.Librarian, "NV0007");

        var outcome = await RunAsync(Email, Password);

        Assert.Equal(BootstrapOutcome.Created, outcome);
        Assert.Equal(3, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_RunningTwice_CreatesOnlyOneAdmin()
    {
        Assert.Equal(BootstrapOutcome.Created, await RunAsync(Email, Password));
        Assert.Equal(BootstrapOutcome.AdminAlreadyExists, await RunAsync(Email, Password));

        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_OnlyOneVariable_FailsFast_NamesBothVariables_CreatesNothing()
    {
        var onlyEmail = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(Email, null));
        var onlyPassword = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(null, Password));

        Assert.Contains(BootstrapAdmin.EmailKey, onlyEmail.Message);
        Assert.Contains(BootstrapAdmin.PasswordKey, onlyEmail.Message);
        Assert.DoesNotContain(Password, onlyPassword.Message);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Theory]
    [InlineData("1234567")] // 7: dưới biên
    [InlineData("a")]
    public async Task D_A5_PasswordUnder8Chars_FailsFast_WithoutEchoingThePassword(string password)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(Email, password));

        Assert.Contains(BootstrapAdmin.PasswordKey, ex.Message);
        Assert.DoesNotContain($"'{password}'", ex.Message);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_PasswordOf8Chars_IsAccepted()
    {
        Assert.Equal(BootstrapOutcome.Created, await RunAsync(Email, "12345678"));
    }

    [Theory]
    [InlineData("khong-phai-email")]
    [InlineData("a@")]
    public async Task D_A5_InvalidEmail_FailsFast(string email)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(email, Password));

        Assert.Contains(BootstrapAdmin.EmailKey, ex.Message);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_EmailOfANonAdminAccount_FailsFast_InsteadOfSilentlySkipping()
    {
        await AddUserAsync(UserRole.Reader, "22520001", email: "admin.goc@libero.local");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(Email, Password));

        Assert.Contains(BootstrapAdmin.EmailKey, ex.Message);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_TwoInstancesStartingTogether_CreateExactlyOneAdmin()
    {
        var results = await Concurrent.RunTogetherAsync(
            () => RunAsync(Email, Password),
            () => RunAsync(Email, Password),
            () => RunAsync(Email, Password));

        Assert.Single(results, r => r == BootstrapOutcome.Created);
        Assert.Equal(2, results.Count(r => r == BootstrapOutcome.AdminAlreadyExists));
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(1, await db.Users.CountAsync(u => u.Role == UserRole.Admin));
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.AccountCreated));
    }

    // ---------- Toàn host (Program.cs gọi bootstrap lúc khởi động) ----------

    [Fact]
    public async Task D_A5_Host_WithVariables_CreatesAdminOnStartup_AndAdminCanLogIn()
    {
        await using var factory = HostWith(Email, Password);

        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "admin.goc@libero.local", Password = Password }, Web);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(UserRole.Admin, (await login.Content.ReadFromJsonAsync<LoginResponse>(Web))!.Role);
        // Đăng nhập được bằng mã người dùng AD0001 (D-A5).
        var byCode = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "AD0001", Password = Password }, Web);
        Assert.Equal(HttpStatusCode.OK, byCode.StatusCode);
    }

    [Fact]
    public async Task D_A5_Host_WithoutVariables_StartsAndCreatesNoAccount()
    {
        await using var factory = HostWith(null, null);

        var health = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task D_A5_Host_WithWeakPassword_RefusesToStart()
    {
        await using var factory = HostWith(Email, "ngan");

        var ex = await Assert.ThrowsAnyAsync<Exception>(async () => await factory.CreateClient().GetAsync("/health"));

        Assert.Contains(BootstrapAdmin.PasswordKey, ex.ToString());
        Assert.DoesNotContain("'ngan'", ex.ToString());
        Assert.Equal(0, await CountUsersAsync());
    }

    // ---------- Hỗ trợ ----------

    private PostgresApiFactory HostWith(string? email, string? password)
    {
        var values = new Dictionary<string, string?>
        {
            [BootstrapAdmin.EmailKey] = email ?? "",
            [BootstrapAdmin.PasswordKey] = password ?? ""
        };
        return new PostgresApiFactory(_connectionString, values);
    }

    private async Task<BootstrapOutcome> RunAsync(string? email, string? password, ILogger<AdminBootstrapper>? logger = null)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var access = TestHttp.NoRequest();
        var audit = new AuditLogWriter(db, TestHttp.CurrentUser(access), access);
        var bootstrapper = new AdminBootstrapper(db, audit, TimeProvider.System, logger ?? new CollectingLogger<AdminBootstrapper>());
        return await bootstrapper.RunAsync(email, password);
    }

    private async Task<int> CountUsersAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.CountAsync();
    }

    private async Task<List<User>> ReadUsersAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.AsNoTracking().ToListAsync();
    }

    private async Task AddUserAsync(UserRole role, string code, UserStatus status = UserStatus.Active, string? email = null)
    {
        var user = Seed.NewUser(role);
        user.UserCode = code;
        user.Status = status;
        if (email is not null)
            user.Email = email;
        if (status == UserStatus.Locked)
        {
            user.LockReason = "Khóa để kiểm thử";
            user.LockedAt = DateTimeOffset.UtcNow;
        }

        await using var db = PostgresFixture.NewContext(_connectionString);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    private sealed class CollectingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
