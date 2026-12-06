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
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-103: kiểm thử tích hợp trên PostgreSQL thật cho <c>GET/PUT /api/me</c> và <c>PUT /api/me/password</c>
/// (CONTRACT_MAPPING #6–#8, UC-18, FR-ACC-01/02, BR-26, BR-27, BR-32, BR-36, D-09, D-25).
/// Endpoint dùng chung cho mọi vai trò, nên không có test 403 "sai vai trò" (không có vai trò nào bị cấm);
/// 403 duy nhất là <c>ACCOUNT_LOCKED</c> của hook D-27. Danh tính lấy từ JWT, request không có UserId nên "truy cập chéo"
/// được kiểm bằng cách xác nhận hồ sơ người khác không bao giờ bị đọc hay sửa.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class MeEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Password = "Pa55word!";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- GET /me ----------

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    [InlineData(UserRole.Admin)]
    public async Task FR_ACC_01_Get_ReturnsOwnProfile_ForEveryRole(UserRole role)
    {
        var user = await AddUserAsync(role, identityNumber: "079" + Random.Shared.NextInt64(100_000_000, 999_999_999), phone: "0912345678");

        var response = await As(user).GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<UserDto>(Web);
        Assert.NotNull(dto);
        Assert.Equal((int)user.UserId, dto.UserId);
        Assert.Equal(user.UserCode, dto.UserCode);
        Assert.Equal(user.FullName, dto.FullName);
        Assert.Equal(user.Email, dto.Email);
        Assert.Equal("0912345678", dto.Phone);
        Assert.Equal(user.IdentityNumber, dto.IdentityNumber);
        Assert.Equal(role, dto.Role);
        Assert.Equal(UserStatus.Active, dto.Status);
        Assert.Equal(TimeSpan.Zero, dto.CreatedAt.Offset); // D-19: UTC
    }

    [Fact]
    public async Task FR_ACC_01_Get_NeverReturnsPasswordHashOrCounters()
    {
        var user = await AddUserAsync();

        var json = await (await As(user).GetAsync("/api/me")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("$2", json); // tiền tố băm BCrypt
        Assert.DoesNotContain("failedLogin", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("lockReason", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BR_32_Get_ReturnsOnlyTheOwnerOfTheToken_NotAnotherUser()
    {
        var alice = await AddUserAsync();
        var bob = await AddUserAsync(UserRole.Librarian);

        var asAlice = await (await As(alice).GetAsync("/api/me")).Content.ReadFromJsonAsync<UserDto>(Web);
        var asBob = await (await As(bob).GetAsync("/api/me")).Content.ReadFromJsonAsync<UserDto>(Web);

        Assert.Equal(alice.UserCode, asAlice!.UserCode);
        Assert.Equal(bob.UserCode, asBob!.UserCode);
        Assert.NotEqual(asAlice.Email, asBob.Email);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task BR_41_Me_WithoutToken_Returns401(string method)
    {
        var client = _factory.CreateClient();
        var response = method == "GET"
            ? await client.GetAsync("/api/me")
            : await client.PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên" }, Web);

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BR_41_ChangePassword_WithoutToken_Returns401_AndChangesNothing()
    {
        var user = await AddUserAsync();

        var response = await _factory.CreateClient().PutAsJsonAsync(
            "/api/me/password", new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "NewPa55word!" }, Web);

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, (await ReloadAsync(user.UserId)).PasswordHash));
    }

    [Fact]
    public async Task D_27_Me_WithTokenOfLockedAccount_Returns403AccountLocked()
    {
        var user = await AddUserAsync(status: UserStatus.Locked);

        var response = await As(user).GetAsync("/api/me");

        var error = await AssertErrorAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BR_41_Me_WithTokenOfDeletedAccount_Returns401()
    {
        var response = await _factory.CreateClient().AsRole(UserRole.Reader, userId: 987_654).GetAsync("/api/me");

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
    }

    // ---------- PUT /me: happy path ----------

    [Fact]
    public async Task FR_ACC_01_Put_UpdatesNameAndPhone_ReturnsUpdatedDto_AndKeepsProtectedFields()
    {
        var user = await AddUserAsync(UserRole.Librarian, identityNumber: "079123456789");
        var before = await ReloadAsync(user.UserId);

        var response = await As(user).PutAsJsonAsync("/api/me",
            new UpdateProfileRequest { FullName = "  Nguyễn Thị Mới  ", Phone = "0987 654 321" }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<UserDto>(Web);
        Assert.Equal("Nguyễn Thị Mới", dto!.FullName); // cắt khoảng trắng
        Assert.Equal("0987654321", dto.Phone); // bỏ khoảng trắng
        Assert.Equal(user.Email, dto.Email); // Email null = giữ nguyên

        var after = await ReloadAsync(user.UserId);
        Assert.Equal("Nguyễn Thị Mới", after.FullName);
        Assert.Equal("0987654321", after.Phone);
        // Không đổi Role/Status/IdentityNumber/UserCode/hash.
        Assert.Equal(UserRole.Librarian, after.Role);
        Assert.Equal(UserStatus.Active, after.Status);
        Assert.Equal("079123456789", after.IdentityNumber);
        Assert.Equal(before.UserCode, after.UserCode);
        Assert.Equal(before.PasswordHash, after.PasswordHash);
        Assert.True(after.UpdatedAt > before.UpdatedAt, "updated_at phải tăng (bảng users không có trigger).");
    }

    [Fact]
    public async Task FR_ACC_01_Put_ExtraRoleOrStatusFieldsInBody_AreIgnored()
    {
        var user = await AddUserAsync(UserRole.Reader);
        var body = new StringContent(
            """{"fullName":"Tên mới","role":"Admin","status":"Locked","userCode":"AD9999","identityNumber":"X"}""",
            Encoding.UTF8, "application/json");

        var response = await As(user).PutAsync("/api/me", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await ReloadAsync(user.UserId);
        Assert.Equal("Tên mới", after.FullName);
        Assert.Equal(UserRole.Reader, after.Role);
        Assert.Equal(UserStatus.Active, after.Status);
        Assert.Equal(user.UserCode, after.UserCode);
        Assert.Equal(user.IdentityNumber, after.IdentityNumber);
    }

    [Fact]
    public async Task BR_26_Put_ChangesEmail_StoredLowerCase_AndLoginWorksWithNewEmail()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me",
            new UpdateProfileRequest { FullName = user.FullName, Email = "  New.Mail@Test.LOCAL " }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("new.mail@test.local", (await response.Content.ReadFromJsonAsync<UserDto>(Web))!.Email);
        Assert.Equal("new.mail@test.local", (await ReloadAsync(user.UserId)).Email);

        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = "new.mail@test.local", Password = Password }, Web);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task BR_26_Put_SameEmailInDifferentCase_IsNotADuplicateOfItself()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me",
            new UpdateProfileRequest { FullName = "Tên khác", Email = user.Email.ToUpperInvariant() }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(user.Email, (await ReloadAsync(user.UserId)).Email);
    }

    [Fact]
    public async Task FR_ACC_01_Put_BlankPhone_ClearsIt()
    {
        var user = await AddUserAsync(phone: "0912345678");

        var response = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = user.FullName, Phone = "   " }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await ReloadAsync(user.UserId)).Phone);
    }

    // ---------- PUT /me: lỗi ----------

    [Fact]
    public async Task BR_26_Put_EmailOfAnotherAccount_Returns409DuplicateEmail_AndChangesNothing()
    {
        var owner = await AddUserAsync();
        var other = await AddUserAsync();
        var before = await ReloadAsync(owner.UserId);

        // Khác hoa/thường vẫn là trùng (BR-26).
        var response = await As(owner).PutAsJsonAsync("/api/me",
            new UpdateProfileRequest { FullName = "Tên không được lưu", Email = other.Email.ToUpperInvariant() }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateEmail, error.Code);
        var after = await ReloadAsync(owner.UserId);
        Assert.Equal(before.FullName, after.FullName); // không lưu một phần
        Assert.Equal(before.Email, after.Email);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(0, await CountAuditAsync(AuditActions.ProfileUpdated));
    }

    [Theory]
    [InlineData("", "FullName")]
    [InlineData("   ", "FullName")]
    public async Task FR_ACC_01_Put_BlankFullName_Returns400WithFieldErrors(string fullName, string field)
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = fullName }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task FR_ACC_01_Put_FullNameBoundary_100Ok_101Rejected()
    {
        var user = await AddUserAsync();

        var ok = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = new string('a', 100) }, Web);
        var tooLong = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = new string('a', 101) }, Web);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var error = await AssertErrorAsync(tooLong, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "FullName", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("khong-phai-email")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BR_26_Put_InvalidEmail_Returns400WithFieldErrors_AndKeepsOldEmail(string email)
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên", Email = email }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "Email", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(user.Email, (await ReloadAsync(user.UserId)).Email);
    }

    [Fact]
    public async Task BR_26_Put_EmailOver100Chars_Returns400()
    {
        var user = await AddUserAsync();
        var email = new string('a', 92) + "@test.vn"; // 100 ký tự: biên hợp lệ
        var tooLong = new string('a', 93) + "@test.vn"; // 101

        var ok = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên", Email = email }, Web);
        var bad = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên", Email = tooLong }, Web);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var error = await AssertErrorAsync(bad, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "Email", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("abcdefghij")] // chữ
    [InlineData("12345678")] // 8 chữ số: dưới biên 9
    [InlineData("1234567890123456")] // 16 chữ số: trên giới hạn 15 của contract
    [InlineData("+84912345678")] // dấu '+': ngoài quy tắc 9-15 chữ số
    public async Task FR_ACC_01_Put_InvalidPhone_Returns400WithFieldErrors(string phone)
    {
        var user = await AddUserAsync(phone: "0912345678");

        var response = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên", Phone = phone }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "Phone", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("0912345678", (await ReloadAsync(user.UserId)).Phone);
    }

    [Theory]
    [InlineData("123456789")] // 9: biên dưới
    [InlineData("123456789012345")] // 15: biên trên
    public async Task FR_ACC_01_Put_PhoneBoundaries_Accepted(string phone)
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên", Phone = phone }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task FR_ACC_01_Put_MalformedBody_Returns400()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsync("/api/me", new StringContent("{khong phai json", Encoding.UTF8, "application/json"));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
    }

    // ---------- PUT /me: Audit (BR-36) và tranh chấp ----------

    [Fact]
    public async Task BR_36_Put_WritesOneAuditRow_WithActorAndBeforeAfter()
    {
        var user = await AddUserAsync(phone: "0912345678");

        await As(user).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "Tên sau khi đổi", Phone = "0999888777" }, Web);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var rows = await db.AuditLogs.Where(a => a.Action == AuditActions.ProfileUpdated).ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(user.UserId, row.UserId);
        Assert.Equal("User", row.EntityType);
        Assert.Equal(user.UserCode, row.EntityId);
        using var details = JsonDocument.Parse(row.Details);
        Assert.Equal("Tên sau khi đổi", details.RootElement.GetProperty("after").GetProperty("fullName").GetString());
        Assert.Equal(user.FullName, details.RootElement.GetProperty("before").GetProperty("fullName").GetString());
        Assert.Equal("0999888777", details.RootElement.GetProperty("after").GetProperty("phone").GetString());
        Assert.False(details.RootElement.GetProperty("after").TryGetProperty("email", out _), "Email không đổi nên không có trong after.");
    }

    [Fact]
    public async Task FR_ACC_01_Put_NothingChanged_WritesNothing_NoAuditNoUpdatedAtChange()
    {
        var user = await AddUserAsync(phone: "0912345678");
        var before = await ReloadAsync(user.UserId);

        var response = await As(user).PutAsJsonAsync("/api/me",
            new UpdateProfileRequest { FullName = user.FullName, Email = user.Email, Phone = "0912345678" }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before.UpdatedAt, (await ReloadAsync(user.UserId)).UpdatedAt);
        Assert.Equal(0, await CountAuditAsync(AuditActions.ProfileUpdated));
    }

    [Fact]
    public async Task BR_26_BR_38_Put_TwoUsersTakeTheSameNewEmailAtOnce_ExactlyOneSucceeds_OtherGets409()
    {
        var a = await AddUserAsync();
        var b = await AddUserAsync();
        var contested = $"tranh-chap-{Guid.NewGuid():N}@test.local";

        var results = await Concurrent.SendTogetherAsync(
            () => As(a).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "A", Email = contested }, Web),
            () => As(b).PutAsJsonAsync("/api/me", new UpdateProfileRequest { FullName = "B", Email = contested }, Web));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateEmail, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(1, await db.Users.CountAsync(u => u.Email == contested));
    }

    // ---------- PUT /me/password ----------

    [Fact]
    public async Task FR_ACC_02_BR_27_ChangePassword_Succeeds_OldStopsWorking_NewWorks_HashIsBcrypt12()
    {
        var user = await AddUserAsync();
        var before = await ReloadAsync(user.UserId);

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "MatKhauMoi#2026" }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync()); // 200 trống

        var after = await ReloadAsync(user.UserId);
        Assert.NotEqual(before.PasswordHash, after.PasswordHash);
        Assert.DoesNotContain("MatKhauMoi#2026", after.PasswordHash);
        Assert.Matches(@"^\$2[aby]\$12\$", after.PasswordHash); // BCrypt, work factor 12
        Assert.True(after.UpdatedAt > before.UpdatedAt);

        var client = _factory.CreateClient();
        var oldLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Identifier = user.Email, Password = Password }, Web);
        var newLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Identifier = user.Email, Password = "MatKhauMoi#2026" }, Web);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    [InlineData(UserRole.Admin)]
    public async Task FR_ACC_02_ChangePassword_WorksForEveryRole(UserRole role)
    {
        var user = await AddUserAsync(role);

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "AnotherPass1" }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task FR_ACC_02_ChangePassword_WrongCurrent_Returns409_KeepsHash_AuditsFailure_DoesNotTouchLoginCounter()
    {
        var user = await AddUserAsync();
        var before = await ReloadAsync(user.UserId);

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = "SaiMatKhau!", NewPassword = "MatKhauMoi#2026" }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.WrongCurrentPassword, error.Code);

        var after = await ReloadAsync(user.UserId);
        Assert.Equal(before.PasswordHash, after.PasswordHash);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(0, after.FailedLoginCount); // D-35: không dồn vào bộ đếm khóa tài khoản của đăng nhập
        Assert.Equal(UserStatus.Active, after.Status);

        // Lần thử sai vẫn được ghi dù request trả lỗi (transaction commit), và không chứa mật khẩu.
        await using var db = PostgresFixture.NewContext(_connectionString);
        var row = Assert.Single(await db.AuditLogs.Where(a => a.Action == AuditActions.PasswordChangeFailed).ToListAsync());
        Assert.Equal(user.UserId, row.UserId);
        Assert.Equal(user.UserCode, row.EntityId);
        Assert.DoesNotContain("SaiMatKhau", row.Details);
        Assert.DoesNotContain("MatKhauMoi", row.Details);
    }

    [Fact]
    public async Task BR_36_ChangePassword_Success_WritesAuditWithoutAnyPassword()
    {
        var user = await AddUserAsync();

        await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "MatKhauMoi#2026" }, Web);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var row = Assert.Single(await db.AuditLogs.Where(a => a.Action == AuditActions.PasswordChanged).ToListAsync());
        Assert.Equal(user.UserId, row.UserId);
        Assert.DoesNotContain(Password, row.Details);
        Assert.DoesNotContain("MatKhauMoi", row.Details);
        Assert.Equal(0, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.PasswordChangeFailed));
    }

    [Fact]
    public async Task BR_27_ChangePassword_NewPasswordBoundary_7Rejected_8Accepted()
    {
        var user = await AddUserAsync();

        var seven = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "1234567" }, Web);
        var eight = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "12345678" }, Web);

        var error = await AssertErrorAsync(seven, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "NewPassword", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, eight.StatusCode);
    }

    [Fact]
    public async Task D_25_ChangePassword_NewSameAsCurrent_Returns400_OnNewPasswordField()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = Password }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "NewPassword", StringComparison.OrdinalIgnoreCase));
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, (await ReloadAsync(user.UserId)).PasswordHash));
    }

    [Fact]
    public async Task FR_ACC_02_ChangePassword_BlankCurrent_Returns400()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = "", NewPassword = "MatKhauMoi#2026" }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains(error.FieldErrors!.Keys, k => string.Equals(k, "CurrentPassword", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, await CountAuditAsync(AuditActions.PasswordChangeFailed)); // lỗi dữ liệu, chưa kiểm mật khẩu
    }

    [Fact]
    public async Task FR_ACC_02_ChangePassword_TooLongPasswords_Return400_BeforeHashing()
    {
        var user = await AddUserAsync();
        var tooLong = new string('x', 129);

        var current = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = tooLong, NewPassword = "MatKhauMoi#2026" }, Web);
        var next = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = tooLong }, Web);

        await AssertErrorAsync(current, HttpStatusCode.BadRequest);
        await AssertErrorAsync(next, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FR_ACC_02_ChangePassword_ShortNewAndWrongCurrent_Returns400_NotAProbeOfTheCurrentPassword()
    {
        var user = await AddUserAsync();

        var response = await As(user).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = "SaiMatKhau!", NewPassword = "ngan" }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
    }

    [Fact]
    public async Task BR_32_ChangePassword_OnlyChangesTheOwnerOfTheToken()
    {
        var alice = await AddUserAsync();
        var bob = await AddUserAsync();
        var bobBefore = (await ReloadAsync(bob.UserId)).PasswordHash;

        await As(alice).PutAsJsonAsync("/api/me/password",
            new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "MatKhauMoi#2026" }, Web);

        Assert.Equal(bobBefore, (await ReloadAsync(bob.UserId)).PasswordHash);
    }

    [Fact]
    public async Task BR_38_ChangePassword_TwoRequestsWithTheSameCurrentPassword_ExactlyOneSucceeds_OtherGets409()
    {
        var user = await AddUserAsync();

        var results = await Concurrent.SendTogetherAsync(
            () => As(user).PutAsJsonAsync("/api/me/password", new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "MatKhauMoi#AAA" }, Web),
            () => As(user).PutAsJsonAsync("/api/me/password", new ChangePasswordRequest { CurrentPassword = Password, NewPassword = "MatKhauMoi#BBB" }, Web));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.WrongCurrentPassword, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);

        // Mật khẩu cuối cùng là đúng một trong hai, không hỏng.
        var hash = (await ReloadAsync(user.UserId)).PasswordHash;
        Assert.True(BCrypt.Net.BCrypt.Verify("MatKhauMoi#AAA", hash) ^ BCrypt.Net.BCrypt.Verify("MatKhauMoi#BBB", hash));
    }

    // ---------- Hỗ trợ ----------

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private async Task<User> AddUserAsync(
        UserRole role = UserRole.Reader, UserStatus status = UserStatus.Active, string? identityNumber = null, string? phone = null)
    {
        var user = Seed.NewUser(role);
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4);
        user.Status = status;
        user.IdentityNumber = identityNumber;
        user.Phone = phone;
        user.UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-5); // để so sánh "updated_at tăng" không phụ thuộc độ phân giải đồng hồ
        if (status == UserStatus.Locked)
        {
            user.LockReason = "Khóa để kiểm thử";
            user.LockedAt = DateTimeOffset.UtcNow;
        }

        await using var db = PostgresFixture.NewContext(_connectionString);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<User> ReloadAsync(long userId)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.AsNoTracking().SingleAsync(u => u.UserId == userId);
    }

    private async Task<int> CountAuditAsync(string action)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.AuditLogs.CountAsync(a => a.Action == action);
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
