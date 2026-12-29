using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-102: kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/auth/register</c>
/// (CONTRACT_MAPPING #2, UC-02, FR-AUTH-06, BR-26, BR-27, BR-36).
/// Endpoint công khai nên không có test 401/403 "thiếu token/sai vai trò"; thay vào đó có test xác nhận gọi không token vẫn được
/// và request không thể tự chọn vai trò hay mã người dùng.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class RegisterEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Password = "Pa55word!";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _client = ClientWithRateLimit(10_000);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- Happy path ----------

    [Fact]
    public async Task FR_AUTH_06_Register_Anonymous_Returns201UserDto_ReaderActive_ServerGeneratedCode()
    {
        var response = await RegisterAsync(NewRequest());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<UserDto>(Web);
        Assert.NotNull(dto);
        Assert.True(dto.UserId > 0);
        Assert.Matches(@"^22\d{6}$", dto.UserCode); // BR-26, D-15
        Assert.Equal(UserRole.Reader, dto.Role);
        Assert.Equal(UserStatus.Active, dto.Status);
        Assert.Equal(TimeSpan.Zero, dto.CreatedAt.Offset);

        var stored = await FindByCodeAsync(dto.UserCode);
        Assert.Equal(UserRole.Reader, stored.Role);
        Assert.Equal(UserStatus.Active, stored.Status);
        Assert.Equal(0, stored.FailedLoginCount);
    }

    [Fact]
    public async Task FR_AUTH_06_Register_EchoesTrimmedFields_AndStoresEmailLowerCase()
    {
        var request = NewRequest(email: "  Nguyen.Van.A@Test.LOCAL ", fullName: "  Nguyễn Văn A  ", phone: "090 123 4567", identity: " 0792000123 ");

        var dto = await (await RegisterAsync(request)).Content.ReadFromJsonAsync<UserDto>(Web);

        Assert.NotNull(dto);
        Assert.Equal("nguyen.van.a@test.local", dto.Email); // BR-26: chữ thường
        Assert.Equal("Nguyễn Văn A", dto.FullName);
        Assert.Equal("0901234567", dto.Phone);
        Assert.Equal("0792000123", dto.IdentityNumber);
    }

    [Fact]
    public async Task BR_27_Register_PasswordIsHashedWithBcrypt_AndNeverReturned()
    {
        var request = NewRequest(password: "MatKhauRiêng#2026");

        var response = await RegisterAsync(request);
        var json = await response.Content.ReadAsStringAsync();
        var dto = JsonSerializer.Deserialize<UserDto>(json, Web)!;

        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("$2", json);
        var stored = await FindByCodeAsync(dto.UserCode);
        Assert.StartsWith("$2", stored.PasswordHash);
        Assert.NotEqual("MatKhauRiêng#2026", stored.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("MatKhauRiêng#2026", stored.PasswordHash));
    }

    [Fact]
    public async Task FR_AUTH_06_Register_NewAccount_CanLoginWithTheChosenPassword()
    {
        var request = NewRequest();
        var dto = (await (await RegisterAsync(request)).Content.ReadFromJsonAsync<UserDto>(Web))!;

        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = request.Email, Password = request.Password }, Web);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = (await login.Content.ReadFromJsonAsync<LoginResponse>(Web))!;
        Assert.Equal(UserRole.Reader, body.Role);
        Assert.Equal(dto.UserCode, (await FindByCodeAsync(dto.UserCode)).UserCode);
    }

    [Fact]
    public async Task BR_26_Register_CannotChooseRoleOrUserCode_ExtraFieldsAreIgnored()
    {
        var email = $"{Guid.NewGuid():N}@test.local";
        var identity = Guid.NewGuid().ToString("N")[..12];
        var json = $$"""
            {"fullName":"Kẻ lạ","email":"{{email}}","identityNumber":"{{identity}}","password":"Pa55word!","role":"Admin","userCode":"AD0099","status":"Locked"}
            """;

        var response = await _client.PostAsync("/api/auth/register", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<UserDto>(Web))!;
        Assert.Equal(UserRole.Reader, dto.Role);
        Assert.Equal(UserStatus.Active, dto.Status);
        Assert.NotEqual("AD0099", dto.UserCode);
    }

    // ---------- UserCode (BR-26, D-15) ----------

    [Fact]
    public async Task BR_26_Register_UserCode_IsMaxExistingReaderCodePlusOne_IgnoringOtherFormats()
    {
        await AddUserAsync("22520009", UserRole.Reader);
        await AddUserAsync("22000041", UserRole.Reader);
        await AddUserAsync("NV0099", UserRole.Librarian); // tiền tố khác không ảnh hưởng dãy của Độc giả
        await AddUserAsync("TABC123", UserRole.Reader); // không đúng khuôn: bị bỏ qua

        var dto = (await (await RegisterAsync(NewRequest())).Content.ReadFromJsonAsync<UserDto>(Web))!;

        Assert.Equal("22520010", dto.UserCode);
    }

    [Fact]
    public async Task BR_26_Register_FirstReader_GetsFirstCodeOfTheRange()
    {
        var dto = (await (await RegisterAsync(NewRequest())).Content.ReadFromJsonAsync<UserDto>(Web))!;

        Assert.Equal("22000001", dto.UserCode);
    }

    [Fact]
    public async Task BR_26_Register_CodeSequence_AdvancesAcrossRegistrations()
    {
        var first = (await (await RegisterAsync(NewRequest())).Content.ReadFromJsonAsync<UserDto>(Web))!;
        var second = (await (await RegisterAsync(NewRequest())).Content.ReadFromJsonAsync<UserDto>(Web))!;

        Assert.Equal("22000001", first.UserCode);
        Assert.Equal("22000002", second.UserCode);
    }

    // ---------- Trùng định danh (BR-26) ----------

    [Fact]
    public async Task BR_26_Register_DuplicateEmail_Returns409_DuplicateEmail_CaseInsensitive()
    {
        var first = NewRequest(email: "trung@test.local");
        Assert.Equal(HttpStatusCode.Created, (await RegisterAsync(first)).StatusCode);

        var response = await RegisterAsync(NewRequest(email: "TRUNG@Test.Local"));

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateEmail, error.Code);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_26_Register_DuplicateIdentityNumber_Returns409_DuplicateIdentityNumber()
    {
        Assert.Equal(HttpStatusCode.Created, (await RegisterAsync(NewRequest(identity: "079200001111"))).StatusCode);

        var response = await RegisterAsync(NewRequest(identity: "079200001111"));

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateIdentityNumber, error.Code);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_26_Register_EmailOfAnAdminCreatedAccount_IsAlsoTaken()
    {
        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var user = Seed.NewUser(UserRole.Librarian);
            user.Email = "thuthu@test.local";
            user.UserCode = "NV0001";
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        var response = await RegisterAsync(NewRequest(email: "thuthu@test.local"));

        Assert.Equal(ApiErrorCodes.DuplicateEmail, (await AssertErrorAsync(response, HttpStatusCode.Conflict)).Code);
    }

    [Fact]
    public async Task BR_26_Register_DuplicateRejected_DoesNotConsumeNorBreakTheCodeSequence()
    {
        await RegisterAsync(NewRequest(email: "a@test.local"));
        await RegisterAsync(NewRequest(email: "a@test.local")); // 409, rollback

        var next = (await (await RegisterAsync(NewRequest())).Content.ReadFromJsonAsync<UserDto>(Web))!;

        Assert.Equal("22000002", next.UserCode);
    }

    // ---------- 400 (BR-27, BR-45) ----------

    [Fact]
    public async Task BR_27_Register_PasswordOf7Chars_Returns400_FieldErrorOnPassword()
    {
        var response = await RegisterAsync(NewRequest(password: "1234567"));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains(nameof(RegisterRequest.Password), error.FieldErrors!.Keys);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_27_Register_PasswordOfExactly8Chars_IsAccepted()
    {
        var response = await RegisterAsync(NewRequest(password: "12345678"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task BR_45_Register_PasswordOver128Chars_Returns400()
    {
        var response = await RegisterAsync(NewRequest(password: new string('a', 129)));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.Password), error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task BR_45_Register_AllFieldsBlank_Returns400_WithFieldErrorForEachRequiredField()
    {
        // Họ tên chỉ có khoảng trắng qua được DataAnnotations (độ dài 1); test riêng bên dưới kiểm lỗi này ở service.
        var response = await RegisterAsync(new RegisterRequest { FullName = "", Email = "", IdentityNumber = "", Password = "" });

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        foreach (var field in new[] { "FullName", "Email", "IdentityNumber", "Password" })
            Assert.Contains(field, error.FieldErrors.Keys);
    }

    [Fact]
    public async Task BR_45_Register_WhitespaceOnlyFullName_Returns400_FieldErrorOnFullName()
    {
        var response = await RegisterAsync(NewRequest(fullName: "   "));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.FullName), error.FieldErrors!.Keys);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Theory]
    [InlineData("khong-phai-email")]
    [InlineData("thieu@")]
    [InlineData("@thieu.local")]
    [InlineData("reader@lib..vn")] // hai dấu chấm liền (SYS-DF02)
    public async Task BR_45_Register_InvalidEmail_Returns400(string email)
    {
        var response = await RegisterAsync(NewRequest(email: email));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.Email), error.FieldErrors!.Keys);
    }

    [Theory]
    [InlineData("12345")] // quá ngắn
    [InlineData("09012345abc")] // có chữ
    [InlineData("1234567890123456")] // 16 chữ số
    public async Task BR_45_Register_InvalidPhone_Returns400(string phone)
    {
        var response = await RegisterAsync(NewRequest(phone: phone));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.Phone), error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task BR_45_Register_PhoneIsOptional()
    {
        var response = await RegisterAsync(NewRequest(phone: null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<UserDto>(Web))!.Phone);
    }

    [Fact]
    public async Task BR_45_Register_TooLongFields_Return400()
    {
        var response = await RegisterAsync(NewRequest(
            fullName: new string('a', ValidationLimits.FullNameMaxLength + 1),
            identity: new string('1', ValidationLimits.IdentityNumberMaxLength + 1)));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.FullName), error.FieldErrors!.Keys);
        Assert.Contains(nameof(RegisterRequest.IdentityNumber), error.FieldErrors.Keys);
    }

    [Fact]
    public async Task BR_45_Register_EmptyBody_Returns400()
    {
        var response = await _client.PostAsync("/api/auth/register", new StringContent("", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- SYS-DF02: định dạng CCCD/thẻ sinh viên ----------

    [Theory]
    [InlineData("@@##!!")]
    [InlineData("0792 9999")]
    [InlineData("079-299-990")]
    public async Task BR_26_BR_45_Register_IdentityNumberWithSpecialCharacters_Returns400(string identity)
    {
        var response = await RegisterAsync(NewRequest(identity: identity));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(RegisterRequest.IdentityNumber), error.FieldErrors!.Keys);
    }

    [Theory]
    [InlineData("079299990001")] // CCCD 12 số
    [InlineData("SV24520085")]   // mã sinh viên có chữ
    public async Task BR_26_Register_AlphanumericIdentityNumber_IsAccepted(string identity)
    {
        var response = await RegisterAsync(NewRequest(identity: identity));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- Audit (BR-36) ----------

    [Fact]
    public async Task BR_36_Register_WritesAccountCreatedAudit_ActorIsTheNewAccount_WithoutPassword()
    {
        var request = NewRequest(password: "MatKhauBiMat#999");
        var dto = (await (await RegisterAsync(request)).Content.ReadFromJsonAsync<UserDto>(Web))!;

        await using var db = PostgresFixture.NewContext(_connectionString);
        var log = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == AuditActions.AccountCreated && a.EntityId == dto.UserCode);
        Assert.Equal(dto.UserId, (int)log.UserId!.Value);
        Assert.DoesNotContain("MatKhauBiMat", log.Details);
        Assert.DoesNotContain("$2", log.Details);
    }

    [Fact]
    public async Task BR_36_Register_Rejected_WritesNoAudit()
    {
        await RegisterAsync(NewRequest(email: "x@test.local"));
        await RegisterAsync(NewRequest(email: "x@test.local"));

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.AccountCreated));
    }

    // ---------- Đồng thời (BR-26, BR-38) ----------

    [Fact]
    public async Task BR_26_Register_ManyAtOnce_AllSucceed_WithDistinctConsecutiveCodes()
    {
        var results = await Concurrent.RunTogetherAsync(
            Enumerable.Range(0, 6).Select(_ => (Func<Task<HttpResponseMessage>>)(() => RegisterAsync(NewRequest()))).ToArray());

        Assert.All(results, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var codes = new List<string>();
        foreach (var r in results)
            codes.Add((await r.Content.ReadFromJsonAsync<UserDto>(Web))!.UserCode);
        Assert.Equal(6, codes.Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 6).Select(i => $"2200000{i}"), codes.Order());
    }

    [Fact]
    public async Task BR_26_Register_SameEmailAtOnce_ExactlyOneSucceeds_OtherGets409()
    {
        var results = await Concurrent.RunTogetherAsync(
            () => RegisterAsync(NewRequest(email: "dongthoi@test.local")),
            () => RegisterAsync(NewRequest(email: "dongthoi@test.local")),
            () => RegisterAsync(NewRequest(email: "dongthoi@test.local")));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var losers = results.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
        Assert.Equal(2, losers.Count);
        foreach (var loser in losers)
            Assert.Equal(ApiErrorCodes.DuplicateEmail, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_26_Register_SameIdentityNumberAtOnce_ExactlyOneSucceeds_OtherGets409()
    {
        var results = await Concurrent.RunTogetherAsync(
            () => RegisterAsync(NewRequest(identity: "079200777777")),
            () => RegisterAsync(NewRequest(identity: "079200777777")));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var loser = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateIdentityNumber, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
        Assert.Equal(1, await CountUsersAsync());
    }

    // ---------- Giới hạn tần suất (D-31) ----------

    [Fact]
    public async Task D_31_Register_ExceedingRateLimit_Returns429()
    {
        var limited = ClientWithRateLimit(2);

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            codes.Add((await limited.PostAsJsonAsync("/api/auth/register", NewRequest(), Web)).StatusCode);

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests], codes);
    }

    // ---------- Hỗ trợ ----------

    private HttpClient ClientWithRateLimit(int permit)
        => _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:PublicAuth:PermitLimit"] = permit.ToString(),
                ["RateLimiting:PublicAuth:WindowSeconds"] = "60"
            }))).CreateClient();

    private Task<HttpResponseMessage> RegisterAsync(RegisterRequest request)
        => _client.PostAsJsonAsync("/api/auth/register", request, Web);

    private static RegisterRequest NewRequest(
        string? email = null, string? fullName = null, string? phone = "0901234567", string? identity = null, string? password = null)
    {
        var token = Guid.NewGuid().ToString("N");
        return new RegisterRequest
        {
            FullName = fullName ?? "Độc giả " + token[..6],
            Email = email ?? $"{token}@test.local",
            Phone = phone,
            IdentityNumber = identity ?? token[..12],
            Password = password ?? Password
        };
    }

    private async Task AddUserAsync(string code, UserRole role)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        user.UserCode = code;
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    private async Task<User> FindByCodeAsync(string code)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.AsNoTracking().SingleAsync(u => u.UserCode == code);
    }

    private async Task<int> CountUsersAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.CountAsync();
    }

    private static async Task<ApiError> AssertErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal((int)expected, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        return error;
    }
}
