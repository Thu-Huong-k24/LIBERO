using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Persistence;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Admin;

/// <summary>
/// BE-106: <c>GET /api/admin/config</c> trên PostgreSQL thật (CONTRACT_MAPPING #42, UC-15, FR-CFG-01, BR-32, BR-35, NFR-05).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AdminConfigEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Route = "/api/admin/config";
    private const string EncryptedSecret = "ENC:v1:c2VjcmV0LWFwcC1wYXNzd29yZA==";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private User _admin = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _admin = await AddUserAsync(UserRole.Admin);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- 401 / 403 ----------

    [Fact]
    public async Task FR_CFG_01_BR_32_GetConfig_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().Anonymous().GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task FR_CFG_01_BR_32_GetConfig_NonAdmin_Returns403(UserRole role)
    {
        var user = await AddUserAsync(role);

        var response = await As(user).GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task FR_CFG_01_GetConfig_LockedAdmin_Returns403_AccountLocked()
    {
        var locked = await AddUserAsync(UserRole.Admin, UserStatus.Locked);

        var response = await As(locked).GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await response.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    // ---------- Happy path ----------

    [Fact]
    public async Task FR_CFG_01_BR_35_GetConfig_NoRows_ReturnsDefaults()
    {
        var config = await GetAsync();

        Assert.Equal(5, config.Business.MaxBooks);
        Assert.Equal(14, config.Business.LoanDays);
        Assert.Equal(5000m, config.Business.FineRate);
        Assert.Equal(72, config.Business.ReserveHours);
        Assert.Equal(string.Empty, config.Smtp.Server);
        Assert.Equal(587, config.Smtp.Port);
        Assert.Equal(string.Empty, config.Smtp.SenderEmail);
        Assert.True(config.Smtp.EnableSsl);
        Assert.False(config.Smtp.IsAppPasswordSet);
    }

    [Fact]
    public async Task FR_CFG_01_BR_35_GetConfig_ReturnsStoredValues()
    {
        await SetAsync(
            ("MaxBooks", "3"), ("LoanDays", "21"), ("FineRate", "7500"), ("ReserveHours", "48"),
            (SystemConfigKeys.SmtpHost, "\"smtp.gmail.com\""), (SystemConfigKeys.SmtpPort, "465"),
            (SystemConfigKeys.SmtpSenderEmail, "\"thuvien@example.com\""), (SystemConfigKeys.SmtpEnableSsl, "false"),
            (SystemConfigKeys.SmtpPasswordEncrypted, $"\"{EncryptedSecret}\""));

        var config = await GetAsync();

        Assert.Equal(3, config.Business.MaxBooks);
        Assert.Equal(21, config.Business.LoanDays);
        Assert.Equal(7500m, config.Business.FineRate);
        Assert.Equal(48, config.Business.ReserveHours);
        Assert.Equal("smtp.gmail.com", config.Smtp.Server);
        Assert.Equal(465, config.Smtp.Port);
        Assert.Equal("thuvien@example.com", config.Smtp.SenderEmail);
        Assert.False(config.Smtp.EnableSsl);
        Assert.True(config.Smtp.IsAppPasswordSet);
    }

    [Fact]
    public async Task FR_CFG_01_GetConfig_SeedValues_AppPasswordEmpty_IsNotSet()
    {
        // Đúng các dòng SMTP của database/seed/0002_seed_reference_data.sql.
        await SetAsync(
            (SystemConfigKeys.SmtpHost, "\"\""), (SystemConfigKeys.SmtpPort, "587"), (SystemConfigKeys.SmtpSenderEmail, "\"\""),
            (SystemConfigKeys.SmtpEnableSsl, "true"), (SystemConfigKeys.SmtpPasswordEncrypted, "\"\""));

        var config = await GetAsync();

        Assert.Equal(string.Empty, config.Smtp.Server);
        Assert.Equal(587, config.Smtp.Port);
        Assert.True(config.Smtp.EnableSsl);
        Assert.False(config.Smtp.IsAppPasswordSet);
    }

    [Fact]
    public async Task NFR_05_GetConfig_NeverReturnsAppPasswordOrItsCiphertext()
    {
        await SetAsync((SystemConfigKeys.SmtpPasswordEncrypted, $"\"{EncryptedSecret}\""));

        var response = await As(_admin).GetAsync(Route);
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(EncryptedSecret, raw);
        using var doc = JsonDocument.Parse(raw);
        var smtpFields = doc.RootElement.GetProperty("smtp").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(["server", "port", "senderEmail", "enableSsl", "isAppPasswordSet"], smtpFields);
        Assert.True(doc.RootElement.GetProperty("smtp").GetProperty("isAppPasswordSet").GetBoolean());
    }

    [Fact]
    public async Task FR_CFG_01_GetConfig_MalformedSmtpValue_Returns500_WithoutLeakingSecret()
    {
        // SmtpPasswordEncrypted sai kiểu (số) → lỗi dữ liệu; thông báo không được lộ giá trị.
        await SetAsync((SystemConfigKeys.SmtpPasswordEncrypted, "123456789"));

        var response = await As(_admin).GetAsync(Route);
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("123456789", raw);
    }

    // ---------- Hỗ trợ ----------

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private async Task<SystemConfigDto> GetAsync()
    {
        var response = await As(_admin).GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SystemConfigDto>(Web))!;
    }

    private async Task SetAsync(params (string Key, string Json)[] values)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        foreach (var (key, json) in values)
            db.SystemConfigs.Add(new SystemConfig { ConfigKey = key, ConfigValue = json, IsSecret = key == SystemConfigKeys.SmtpPasswordEncrypted });
        await db.SaveChangesAsync();
    }

    private async Task<User> AddUserAsync(UserRole role, UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pa55word!", workFactor: 4);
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
}
