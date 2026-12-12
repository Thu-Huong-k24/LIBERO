using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Admin;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Api.Tests.Notifications;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Admin;

/// <summary>
/// BE-107: <c>PUT /api/admin/config</c> (#43) và <c>POST /api/admin/config/smtp-test</c> (#44) trên PostgreSQL thật, SMTP là Mailpit
/// (UC-15, FR-CFG-01/02, BR-11, BR-32, BR-35, BR-36, NFR-05, D-15, D-19).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AdminConfigWriteEndpointTests(PostgresFixture postgres, MailpitFixture mailpit) : IAsyncLifetime, IClassFixture<MailpitFixture>
{
    private const string Route = "/api/admin/config";
    private const string TestRoute = "/api/admin/config/smtp-test";
    private const string AppPassword = "abcd efgh ijkl mnop";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private User _admin = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _admin = await AddUserAsync(UserRole.Admin, $"admin.{Guid.NewGuid():N}@example.com");
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- 401 / 403 ----------

    [Fact]
    public async Task FR_CFG_01_BR_32_Put_WithoutToken_Returns401_AndChangesNothing()
    {
        var response = await _factory.CreateClient().Anonymous().PutAsJsonAsync(Route, BusinessRequest(maxBooks: 9), Web);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountConfigRowsAsync());
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task FR_CFG_01_BR_32_Put_NonAdmin_Returns403_AndChangesNothing(UserRole role)
    {
        var user = await AddUserAsync(role);

        var response = await As(user).PutAsJsonAsync(Route, BusinessRequest(maxBooks: 9), Web);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await CountConfigRowsAsync());
    }

    [Fact]
    public async Task FR_CFG_02_SmtpTest_WithoutToken_Returns401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().PostAsync(TestRoute, null)).StatusCode);

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task FR_CFG_02_SmtpTest_NonAdmin_Returns403(UserRole role)
    {
        var user = await AddUserAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await As(user).PostAsync(TestRoute, null)).StatusCode);
    }

    // ---------- PUT: tham số nghiệp vụ ----------

    [Fact]
    public async Task FR_CFG_01_BR_35_BR_36_PutBusiness_SavesValues_ReturnsDto_AndWritesAudit()
    {
        var dto = await PutOkAsync(BusinessRequest(maxBooks: 7, loanDays: 21, fineRate: 7500m, reserveHours: 48));

        Assert.Equal(7, dto.Business.MaxBooks);
        Assert.Equal(21, dto.Business.LoanDays);
        Assert.Equal(7500m, dto.Business.FineRate);
        Assert.Equal(48, dto.Business.ReserveHours);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var rows = await db.SystemConfigs.AsNoTracking().ToDictionaryAsync(c => c.ConfigKey);
        Assert.Equal("7", rows["MaxBooks"].ConfigValue);
        Assert.Equal(_admin.UserId, rows["MaxBooks"].UpdatedBy);

        var log = Assert.Single(await AuditAsync(AuditActions.ConfigChanged));
        Assert.Equal(_admin.UserId, log.UserId);
        Assert.Equal("Business", log.EntityId);
        using var details = JsonDocument.Parse(log.Details);
        Assert.Equal(5, details.RootElement.GetProperty("before").GetProperty("maxBooks").GetInt32());
        Assert.Equal(7, details.RootElement.GetProperty("after").GetProperty("maxBooks").GetInt32());
    }

    [Fact]
    public async Task BR_35_PutBusiness_AppliesToNextTransaction_NotRetroactively()
    {
        var reader = await AddUserAsync(UserRole.Reader);
        Loan loan;
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db);
            loan = Seed.NewLoan(reader.UserId, copies[0].BookCopyId);
            db.Loans.Add(loan);
            await db.SaveChangesAsync();
        }

        await PutOkAsync(BusinessRequest(maxBooks: 2, loanDays: 30));

        // Giao dịch sau đọc tham số mới.
        using (var scope = _factory.Services.CreateScope())
        {
            var current = await scope.ServiceProvider.GetRequiredService<IBusinessParametersProvider>().GetAsync();
            Assert.Equal(2, current.MaxBooks);
            Assert.Equal(30, current.LoanDays);
        }

        // Phiếu đã lập giữ nguyên hạn trả.
        await using var check = PostgresFixture.NewContext(_connectionString);
        var stored = await check.Loans.AsNoTracking().SingleAsync(l => l.LoanId == loan.LoanId);
        Assert.Equal(loan.DueDate.ToUniversalTime(), stored.DueDate.ToUniversalTime(), TimeSpan.FromMilliseconds(1));
    }

    [Theory]
    [InlineData(50, 90, 168)]
    [InlineData(1, 1, 1)]
    public async Task BR_35_PutBusiness_RangeBoundaries_Accepted(int maxBooks, int loanDays, int reserveHours)
    {
        var dto = await PutOkAsync(BusinessRequest(maxBooks: maxBooks, loanDays: loanDays, fineRate: 0.01m, reserveHours: reserveHours));

        Assert.Equal(maxBooks, dto.Business.MaxBooks);
        Assert.Equal(0.01m, dto.Business.FineRate);
    }

    [Theory]
    [InlineData(51, 14, 5000, 72, "Business.MaxBooks")]
    [InlineData(5, 91, 5000, 72, "Business.LoanDays")]
    [InlineData(5, 14, 5000, 169, "Business.ReserveHours")]
    public async Task BR_35_PutBusiness_AboveSrsRange_Returns400_WithFieldError_AndChangesNothing(
        int maxBooks, int loanDays, int fineRate, int reserveHours, string field)
    {
        var response = await AdminClient().PutAsJsonAsync(Route, BusinessRequest(maxBooks, loanDays, fineRate, reserveHours), Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(field), string.Join(",", error.FieldErrors.Keys));
        Assert.Equal(0, await CountConfigRowsAsync());
        Assert.Empty(await AuditAsync(AuditActions.ConfigChanged));
    }

    [Theory]
    [InlineData(0, 14, 5000, 72)]
    [InlineData(5, 0, 5000, 72)]
    [InlineData(5, 14, 0, 72)]
    [InlineData(5, 14, -1, 72)]
    [InlineData(5, 14, 5000, 0)]
    public async Task UC_15_E1_PutBusiness_NotPositive_Returns400_WithFieldErrors(int maxBooks, int loanDays, int fineRate, int reserveHours)
    {
        var response = await AdminClient().PutAsJsonAsync(Route, BusinessRequest(maxBooks, loanDays, fineRate, reserveHours), Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.NotEmpty(error.FieldErrors!);
        Assert.Equal(0, await CountConfigRowsAsync());
    }

    [Fact]
    public async Task FR_CFG_01_Put_NoGroup_Returns400_WithFieldErrors()
    {
        var response = await AdminClient().PutAsJsonAsync(Route, new { }, Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotEmpty(error.FieldErrors!);
    }

    [Fact]
    public async Task BR_36_PutBusiness_SameValues_Returns200_WithoutAudit()
    {
        await PutOkAsync(BusinessRequest()); // đúng mặc định 5 / 14 / 5000 / 72

        Assert.Empty(await AuditAsync(AuditActions.ConfigChanged));
        Assert.Equal(0, await CountConfigRowsAsync());
    }

    // ---------- PUT: SMTP ----------

    [Fact]
    public async Task NFR_05_D_19_PutSmtp_EncryptsAppPassword_NeverReturnsOrAuditsIt()
    {
        var response = await AdminClient().PutAsJsonAsync(Route, SmtpRequest(appPassword: AppPassword), Web);
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(AppPassword, raw);
        var dto = JsonSerializer.Deserialize<SystemConfigDto>(raw, Web)!;
        Assert.Equal("smtp.gmail.com", dto.Smtp.Server);
        Assert.Equal(587, dto.Smtp.Port);
        Assert.Equal("thuvien@example.com", dto.Smtp.SenderEmail);
        Assert.True(dto.Smtp.EnableSsl);
        Assert.True(dto.Smtp.IsAppPasswordSet);

        var cipher = await StoredPasswordAsync();
        Assert.StartsWith("v1:", cipher);
        Assert.DoesNotContain("abcd", cipher);
        Assert.Equal(AppPassword, Protector().Unprotect(cipher!, DbSmtpSettingsProvider.PasswordPurpose));

        var log = Assert.Single(await AuditAsync(AuditActions.ConfigChanged));
        Assert.Equal("Smtp", log.EntityId);
        Assert.DoesNotContain(AppPassword, log.Details);
        Assert.DoesNotContain(cipher!, log.Details);
        Assert.Contains("đã thay App Password", log.Details);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task D_19_PutSmtp_EmptyAppPassword_KeepsStoredPassword(string? newPassword)
    {
        await PutOkAsync(SmtpRequest(appPassword: AppPassword));
        var before = await StoredPasswordAsync();

        var dto = await PutOkAsync(SmtpRequest(server: "smtp.office365.com", appPassword: newPassword));

        Assert.Equal("smtp.office365.com", dto.Smtp.Server);
        Assert.True(dto.Smtp.IsAppPasswordSet);
        Assert.Equal(before, await StoredPasswordAsync());
    }

    [Fact]
    public async Task D_19_PutSmtp_ClearAppPassword_ClearsStoredPassword_And_RejectsConflictWithNewPassword()
    {
        await PutOkAsync(SmtpRequest(appPassword: AppPassword));

        var conflict = await AdminClient().PutAsJsonAsync(Route, SmtpRequest(appPassword: AppPassword, clearAppPassword: true), Web);
        var conflictError = await ReadErrorAsync(conflict, HttpStatusCode.BadRequest);
        Assert.True(conflictError.FieldErrors!.ContainsKey("Smtp.AppPassword"));

        var cleared = await PutOkAsync(SmtpRequest(appPassword: null, clearAppPassword: true));

        Assert.False(cleared.Smtp.IsAppPasswordSet);
        Assert.Equal(string.Empty, await StoredPasswordAsync());
        var logs = await AuditAsync(AuditActions.ConfigChanged);
        Assert.Contains(logs, l => l.Details is not null && l.Details.Contains("đã xóa App Password"));
    }

    [Fact]
    public async Task FR_CFG_01_PutSmtp_DoesNotTouchBusinessParameters_AndViceVersa()
    {
        await PutOkAsync(BusinessRequest(maxBooks: 8));
        var dto = await PutOkAsync(SmtpRequest(appPassword: AppPassword));

        Assert.Equal(8, dto.Business.MaxBooks);

        var after = await PutOkAsync(BusinessRequest(maxBooks: 9));
        Assert.Equal("smtp.gmail.com", after.Smtp.Server);
        Assert.True(after.Smtp.IsAppPasswordSet);
    }

    [Theory]
    [InlineData("", 587, "thuvien@example.com", "Smtp.Server")]
    [InlineData("   ", 587, "thuvien@example.com", "Smtp.Server")]
    [InlineData("smtp gmail.com", 587, "thuvien@example.com", "Smtp.Server")]
    [InlineData("smtp.gmail.com", 587, "khong-phai-email", "Smtp.SenderEmail")]
    public async Task UC_15_PutSmtp_Invalid_Returns400_WithFieldError(string server, int port, string sender, string field)
    {
        var response = await AdminClient().PutAsJsonAsync(Route, SmtpRequest(server, port, sender), Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => k.EndsWith(field.Split('.')[1], StringComparison.Ordinal));
        Assert.Equal(0, await CountConfigRowsAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public async Task UC_15_PutSmtp_PortOutOfRange_Returns400(int port)
    {
        var response = await AdminClient().PutAsJsonAsync(Route, SmtpRequest(port: port), Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => k.EndsWith("Port", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UC_15_PutSmtp_TooLongAppPassword_Returns400()
    {
        var response = await AdminClient().PutAsJsonAsync(Route, SmtpRequest(appPassword: new string('x', 257)), Web);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.True(error.FieldErrors!.ContainsKey("Smtp.AppPassword"));
    }

    [Fact]
    public async Task BR_36_ConcurrentPuts_AreSerialized_AuditChainIsConsistent()
    {
        var results = await Task.WhenAll(
            AdminClient().PutAsJsonAsync(Route, BusinessRequest(maxBooks: 11), Web),
            AdminClient().PutAsJsonAsync(Route, BusinessRequest(maxBooks: 12), Web));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var logs = (await AuditAsync(AuditActions.ConfigChanged)).OrderBy(l => l.AuditLogId).ToList();
        Assert.Equal(2, logs.Count);
        int Value(AuditLog log, string part)
        {
            using var d = JsonDocument.Parse(log.Details);
            return d.RootElement.GetProperty(part).GetProperty("maxBooks").GetInt32();
        }

        Assert.Equal(5, Value(logs[0], "before"));
        Assert.Equal(Value(logs[0], "after"), Value(logs[1], "before"));
        var final = await GetAsync();
        Assert.Equal(Value(logs[1], "after"), final.Business.MaxBooks);
    }

    // ---------- POST smtp-test ----------

    [Fact]
    public async Task UC_15_E2_D_15_SmtpTest_NotConfigured_Returns502_SmtpTestFailed_AndAuditsFailure()
    {
        var response = await AdminClient().PostAsync(TestRoute, null);

        var error = await ReadErrorAsync(response, HttpStatusCode.BadGateway);
        Assert.Equal(ApiErrorCodes.SmtpTestFailed, error.Code);
        Assert.Contains(MailKitSmtpMailer.NotConfiguredMessage, error.Message);
        var log = Assert.Single(await AuditAsync(AuditActions.SmtpTestSent));
        Assert.Contains("Thất bại", log.Details);
    }

    [Fact]
    public async Task FR_CFG_02_D_15_SmtpTest_UsesSavedConfig_SendsToLoggedInAdmin_WithAppPassword()
    {
        await PutOkAsync(SmtpRequest(mailpit.Host, mailpit.Smtp, "no-reply@libero.local", enableSsl: false, appPassword: AppPassword));

        var response = await AdminClient().PostAsync(TestRoute, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        var received = Assert.Single(await mailpit.FindByRecipientAsync(_admin.Email));
        Assert.Equal(SmtpTestService.TestEmailSubject, received.GetProperty("Subject").GetString());
        Assert.Equal("no-reply@libero.local", received.GetProperty("From").GetProperty("Address").GetString());
        var log = Assert.Single(await AuditAsync(AuditActions.SmtpTestSent));
        Assert.Contains("Thành công", log.Details);
        Assert.DoesNotContain(AppPassword, log.Details);
    }

    [Fact]
    public async Task UC_15_E2_SmtpTest_ServerRejectsPlaintext_WhenSslRequired_Returns502()
    {
        await PutOkAsync(SmtpRequest(mailpit.Host, mailpit.Smtp, "no-reply@libero.local", enableSsl: true));

        var error = await ReadErrorAsync(await AdminClient().PostAsync(TestRoute, null), HttpStatusCode.BadGateway);

        Assert.Equal(ApiErrorCodes.SmtpTestFailed, error.Code);
        Assert.StartsWith(SmtpTestService.SmtpTestFailedPrefix, error.Message);
        Assert.Empty(await mailpit.FindByRecipientAsync(_admin.Email, expected: 0));
    }

    [Fact]
    public async Task NFR_05_SmtpTest_StoredPasswordUndecryptable_Returns502_AskingToReenter()
    {
        await PutOkAsync(SmtpRequest(mailpit.Host, mailpit.Smtp, "no-reply@libero.local", enableSsl: false));
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            db.SystemConfigs.Add(new SystemConfig { ConfigKey = SystemConfigKeys.SmtpPasswordEncrypted, ConfigValue = "\"v1:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"", IsSecret = true });
            await db.SaveChangesAsync();
        }

        var error = await ReadErrorAsync(await AdminClient().PostAsync(TestRoute, null), HttpStatusCode.BadGateway);

        Assert.Equal(ApiErrorCodes.SmtpTestFailed, error.Code);
        Assert.Contains(DbSmtpSettingsProvider.CannotDecryptMessage, error.Message);
    }

    // ---------- Hỗ trợ ----------

    private static UpdateSystemConfigRequest BusinessRequest(int maxBooks = 5, int loanDays = 14, decimal fineRate = 5000m, int reserveHours = 72)
        => new() { Business = new UpdateBusinessParametersRequest { MaxBooks = maxBooks, LoanDays = loanDays, FineRate = fineRate, ReserveHours = reserveHours } };

    private static UpdateSystemConfigRequest SmtpRequest(
        string server = "smtp.gmail.com", int port = 587, string sender = "thuvien@example.com", bool enableSsl = true, string? appPassword = null, bool clearAppPassword = false)
        => new() { Smtp = new UpdateSmtpSettingsRequest { Server = server, Port = port, SenderEmail = sender, EnableSsl = enableSsl, AppPassword = appPassword, ClearAppPassword = clearAppPassword } };

    private static AesGcmSecretProtector Protector()
        => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [AesGcmSecretProtector.ConfigKey] = ApiFactory.TestEncryptionKey }).Build());

    private HttpClient AdminClient() => As(_admin);

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private async Task<SystemConfigDto> PutOkAsync(UpdateSystemConfigRequest request)
    {
        var response = await AdminClient().PutAsJsonAsync(Route, request, Web);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SystemConfigDto>(Web))!;
    }

    private async Task<SystemConfigDto> GetAsync()
        => (await AdminClient().GetFromJsonAsync<SystemConfigDto>(Route, Web))!;

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
    }

    private async Task<int> CountConfigRowsAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.SystemConfigs.CountAsync();
    }

    private async Task<string?> StoredPasswordAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var json = await db.SystemConfigs.AsNoTracking().Where(c => c.ConfigKey == SystemConfigKeys.SmtpPasswordEncrypted).Select(c => c.ConfigValue).SingleOrDefaultAsync();
        return json is null ? null : JsonSerializer.Deserialize<string>(json);
    }

    private async Task<List<AuditLog>> AuditAsync(string action)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.AuditLogs.AsNoTracking().Where(a => a.Action == action).ToListAsync();
    }

    private async Task<User> AddUserAsync(UserRole role, string? email = null)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        if (email is not null)
            user.Email = email;
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
