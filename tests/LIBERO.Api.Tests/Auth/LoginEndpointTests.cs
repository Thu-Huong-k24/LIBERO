using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-101: kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/auth/login</c>
/// (CONTRACT_MAPPING #1, UC-01, FR-AUTH-01/02/03, BR-28, BR-29, BR-36, D-27).
/// Endpoint công khai nên không có test 401 "thiếu token" hay 403 "sai vai trò"; thay vào đó 401/403 ở đây là mã lỗi nghiệp vụ.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class LoginEndpointTests(PostgresFixture postgres) : IAsyncLifetime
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
        _client = ClientWithRateLimit(_factory, permit: 10_000);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- Happy path ----------

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    [InlineData(UserRole.Admin)]
    public async Task FR_AUTH_01_Login_ByEmail_ReturnsTokenAndRoleOfAccount(UserRole role)
    {
        var user = await AddUserAsync(role);

        var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Web);
        Assert.NotNull(body);
        Assert.Equal(role, body.Role);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(body.AccessToken);
        Assert.Equal(user.UserId.ToString(), jwt.GetClaim("sub").Value);
        Assert.Equal(role.ToString(), jwt.GetClaim("role").Value);
        Assert.False(string.IsNullOrEmpty(jwt.Id));
    }

    [Fact]
    public async Task FR_AUTH_01_Login_ByUserCode_ReturnsToken()
    {
        var user = await AddUserAsync(UserRole.Librarian);

        var response = await LoginAsync(user.UserCode, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(UserRole.Librarian, (await response.Content.ReadFromJsonAsync<LoginResponse>(Web))!.Role);
    }

    [Fact]
    public async Task FR_AUTH_01_Login_EmailAndUserCodeAreCaseInsensitiveAndTrimmed()
    {
        // Mã người dùng thật luôn viết hoa (BR-33: "22…", "NV…", "AD…"), khác mã ngẫu nhiên của Seed.
        var user = await AddUserAsync(userCode: "NV" + Random.Shared.Next(100_000, 999_999));

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync("  " + user.Email.ToUpperInvariant() + " ", Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.UserCode.ToLowerInvariant(), Password)).StatusCode);
    }

    [Fact]
    public async Task FR_AUTH_01_Login_ReturnedToken_IsAcceptedByProtectedEndpoint()
    {
        var user = await AddUserAsync();
        var login = await (await LoginAsync(user.Email, Password)).Content.ReadFromJsonAsync<LoginResponse>(Web);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
        request.Headers.Authorization = new("Bearer", login!.AccessToken);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task NFR_06_Login_Response_ContainsOnlyAccessTokenAndRole_NoSecrets()
    {
        var user = await AddUserAsync();

        var response = await LoginAsync(user.Email, Password);
        var raw = await response.Content.ReadAsStringAsync();

        using var doc = JsonDocument.Parse(raw);
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["accessToken", "role"], names);
        Assert.DoesNotContain("$2", raw); // tiền tố băm BCrypt
        Assert.DoesNotContain(Password, raw);
    }

    [Fact]
    public async Task FR_AUTH_01_Login_Success_SetsLastLoginAt()
    {
        var user = await AddUserAsync();
        Assert.Null((await ReloadAsync(user.UserId)).LastLoginAt);

        await LoginAsync(user.Email, Password);

        var after = await ReloadAsync(user.UserId);
        Assert.NotNull(after.LastLoginAt);
        Assert.InRange(DateTimeOffset.UtcNow - after.LastLoginAt.Value, TimeSpan.Zero, TimeSpan.FromMinutes(1));
    }

    // ---------- 401 INVALID_CREDENTIALS ----------

    [Fact]
    public async Task FR_AUTH_02_Login_WrongPassword_Returns401InvalidCredentials_AndCountsFailure()
    {
        var user = await AddUserAsync();

        var response = await LoginAsync(user.Email, "sai-mat-khau");

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(1, (await ReloadAsync(user.UserId)).FailedLoginCount);
    }

    [Fact]
    public async Task FR_AUTH_02_Login_UnknownIdentifier_ReturnsSameErrorAsWrongPassword()
    {
        var user = await AddUserAsync();

        var unknown = await LoginAsync("khong-ton-tai@test.local", Password);
        var wrong = await LoginAsync(user.Email, "sai-mat-khau");

        await AssertInvalidCredentialsAsync(unknown);
        // Không phân biệt "không có tài khoản" và "sai mật khẩu" (không lộ tài khoản nào tồn tại).
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await wrong.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FR_AUTH_02_Login_CorruptedStoredHash_Returns401NotServerError()
    {
        var user = await AddUserAsync(passwordHash: "khong-phai-bcrypt");

        var response = await LoginAsync(user.Email, Password);

        await AssertInvalidCredentialsAsync(response);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("$2a$12$")]
    public async Task FR_AUTH_02_Login_EmptyOrMalformedStoredHash_Returns401NotServerError(string passwordHash)
    {
        var user = await AddUserAsync(passwordHash: passwordHash);

        var response = await LoginAsync(user.Email, Password);

        await AssertInvalidCredentialsAsync(response);
    }

    // ---------- updated_at (không có trigger DB, service phải tự cập nhật) ----------

    [Fact]
    public async Task BR_28_Login_WrongPassword_UpdatesUpdatedAt()
    {
        var user = await AddUserAsync();
        var before = (await ReloadAsync(user.UserId)).UpdatedAt;

        await LoginAsync(user.Email, "sai");

        Assert.True((await ReloadAsync(user.UserId)).UpdatedAt > before);
    }

    [Fact]
    public async Task FR_AUTH_01_Login_Success_UpdatesUpdatedAt()
    {
        var user = await AddUserAsync();
        var before = (await ReloadAsync(user.UserId)).UpdatedAt;

        await LoginAsync(user.Email, Password);

        Assert.True((await ReloadAsync(user.UserId)).UpdatedAt > before);
    }

    [Fact]
    public async Task BR_28_Login_FifthWrongAttempt_UpdatedAtIsNotBeforeLockedAt()
    {
        var user = await AddUserAsync();
        for (var i = 0; i < 5; i++)
            await LoginAsync(user.Email, "sai");

        var after = await ReloadAsync(user.UserId);

        Assert.NotNull(after.LockedAt);
        Assert.True(after.UpdatedAt >= after.LockedAt);
    }

    [Fact]
    public async Task BR_29_Login_LockedAccount_WrongPassword_DoesNotTouchUpdatedAt()
    {
        var user = await AddUserAsync(status: UserStatus.Locked);
        var before = (await ReloadAsync(user.UserId)).UpdatedAt;

        await LoginAsync(user.Email, "sai");

        Assert.Equal(before, (await ReloadAsync(user.UserId)).UpdatedAt);
    }

    // ---------- BR-28: khóa sau 5 lần sai ----------

    [Fact]
    public async Task BR_28_Login_FourWrongThenCorrect_StaysActiveAndResetsCounter()
    {
        var user = await AddUserAsync();

        for (var i = 0; i < 4; i++)
            await AssertInvalidCredentialsAsync(await LoginAsync(user.Email, "sai"));
        Assert.Equal(4, (await ReloadAsync(user.UserId)).FailedLoginCount);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, Password)).StatusCode);

        var after = await ReloadAsync(user.UserId);
        Assert.Equal(0, after.FailedLoginCount);
        Assert.Equal(UserStatus.Active, after.Status);

        // Bộ đếm đã reset: thêm 4 lần sai nữa vẫn chưa khóa.
        for (var i = 0; i < 4; i++)
            await AssertInvalidCredentialsAsync(await LoginAsync(user.Email, "sai"));
        Assert.Equal(UserStatus.Active, (await ReloadAsync(user.UserId)).Status);
    }

    [Fact]
    public async Task BR_28_Login_FifthWrongAttempt_Returns401ButLocksAccountWithReasonAndTimestamp()
    {
        var user = await AddUserAsync();

        for (var i = 0; i < 4; i++)
            await LoginAsync(user.Email, "sai");
        var fifth = await LoginAsync(user.Email, "sai");

        await AssertInvalidCredentialsAsync(fifth); // SRS UC-01: lần sai thứ 5 vẫn là 401
        var after = await ReloadAsync(user.UserId);
        Assert.Equal(UserStatus.Locked, after.Status);
        Assert.Equal(5, after.FailedLoginCount);
        Assert.Equal("Đăng nhập sai 5 lần liên tiếp", after.LockReason);
        Assert.NotNull(after.LockedAt);
    }

    [Fact]
    public async Task BR_28_BR_36_Login_LockingAccount_WritesAuditLogOnceWithoutSecrets()
    {
        var user = await AddUserAsync();

        for (var i = 0; i < 6; i++) // lần thứ 6 đã gặp 403, không được ghi thêm
            await LoginAsync(user.Email, "sai-mat-khau-rieng-tu");

        await using var db = PostgresFixture.NewContext(_connectionString);
        var logs = await db.AuditLogs.Where(a => a.Action == AuditActions.AccountLocked).ToListAsync();
        var log = Assert.Single(logs);
        Assert.Equal("User", log.EntityType);
        Assert.Equal(user.UserCode, log.EntityId);
        Assert.Equal(user.UserId, log.UserId);
        Assert.Contains("Locked", log.Details);
        Assert.DoesNotContain("sai-mat-khau-rieng-tu", log.Details);
    }

    [Fact]
    public async Task BR_28_Login_LockingAccount_NotifiesOnlyActiveAdminsOnce()
    {
        var reader = await AddUserAsync();
        var admin1 = await AddUserAsync(UserRole.Admin);
        var admin2 = await AddUserAsync(UserRole.Admin);
        var lockedAdmin = await AddUserAsync(UserRole.Admin, status: UserStatus.Locked);
        var librarian = await AddUserAsync(UserRole.Librarian);

        for (var i = 0; i < 6; i++)
            await LoginAsync(reader.Email, "sai");

        await using var db = PostgresFixture.NewContext(_connectionString);
        var notes = await db.Notifications.ToListAsync();
        Assert.Equal(2, notes.Count);
        Assert.Equal(new[] { admin1.UserId, admin2.UserId }.Order(), notes.Select(n => n.UserId).Order());
        Assert.DoesNotContain(notes, n => n.UserId == lockedAdmin.UserId || n.UserId == librarian.UserId || n.UserId == reader.UserId);
        Assert.All(notes, n =>
        {
            Assert.Equal(NotificationType.Error, n.NotificationType);
            Assert.True(n.IsImportant);
            Assert.Equal(NotificationTargets.Users, n.TargetScreen);
            Assert.Equal(reader.UserCode, n.TargetRefId);
            Assert.Contains(reader.UserCode, n.Message);
        });
    }

    [Fact]
    public async Task BR_28_Login_WrongAttemptsBelowThreshold_CreateNoAuditOrNotification()
    {
        var reader = await AddUserAsync();
        await AddUserAsync(UserRole.Admin);

        for (var i = 0; i < 4; i++)
            await LoginAsync(reader.Email, "sai");

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Empty(await db.AuditLogs.ToListAsync());
        Assert.Empty(await db.Notifications.ToListAsync());
    }

    // ---------- BR-29: tài khoản Locked ----------

    [Fact]
    public async Task BR_29_Login_LockedAccount_CorrectPassword_Returns403AccountLocked_WithVietnameseMessage()
    {
        var user = await AddUserAsync(status: UserStatus.Locked);

        var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(403, error.Status);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
        Assert.Equal("Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin", error.Message);
    }

    [Fact]
    public async Task BR_29_D_34_Login_LockedAccount_WrongPassword_Returns401_NotRevealingLock()
    {
        var locked = await AddUserAsync(status: UserStatus.Locked);
        var active = await AddUserAsync();

        var lockedResponse = await LoginAsync(locked.Email, "sai-mat-khau");
        var activeResponse = await LoginAsync(active.Email, "sai-mat-khau");

        // Người chưa biết mật khẩu không phân biệt được tài khoản khóa với tài khoản thường (D-34).
        await AssertInvalidCredentialsAsync(lockedResponse);
        Assert.Equal(await activeResponse.Content.ReadAsStringAsync(), await lockedResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BR_29_Login_LockedAccount_DoesNotCountFailureOrNotifyAgain()
    {
        var user = await AddUserAsync(status: UserStatus.Locked);
        await AddUserAsync(UserRole.Admin);

        for (var i = 0; i < 3; i++)
            await AssertInvalidCredentialsAsync(await LoginAsync(user.Email, "sai"));

        Assert.Equal(0, (await ReloadAsync(user.UserId)).FailedLoginCount);
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Empty(await db.Notifications.ToListAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task BR_28_BR_29_Login_AfterLock_CorrectPasswordStillRejected()
    {
        var user = await AddUserAsync();
        for (var i = 0; i < 5; i++)
            await LoginAsync(user.Email, "sai");

        var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await response.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    [Fact]
    public async Task D_27_Login_TokenIssuedBeforeLock_IsRejectedWith403OnNextRequest()
    {
        var user = await AddUserAsync();
        var login = await (await LoginAsync(user.Email, Password)).Content.ReadFromJsonAsync<LoginResponse>(Web);
        for (var i = 0; i < 5; i++)
            await LoginAsync(user.Email, "sai");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/categories");
        request.Headers.Authorization = new("Bearer", login!.AccessToken);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- 400 ----------

    [Theory]
    [InlineData("", "x", "Identifier")]
    [InlineData("   ", "x", "Identifier")]
    [InlineData("a@b.c", "", "Password")]
    public async Task BR_45_Login_BlankField_Returns400WithFieldErrors(string identifier, string password, string field)
    {
        var response = await LoginAsync(identifier, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error?.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey(field));
    }

    [Fact]
    public async Task BR_45_Login_BothBlank_ReportsBothFields()
    {
        var error = await (await LoginAsync("", "")).Content.ReadFromJsonAsync<ApiError>(Web);

        Assert.NotNull(error?.FieldErrors);
        Assert.Contains("Identifier", error.FieldErrors.Keys);
        Assert.Contains("Password", error.FieldErrors.Keys);
    }

    [Fact]
    public async Task BR_45_Login_OversizedInput_Returns400BeforeHashing()
    {
        var tooLongPassword = await LoginAsync("a@b.c", new string('x', 129));
        var tooLongIdentifier = await LoginAsync(new string('a', 101), "x");

        Assert.Equal(HttpStatusCode.BadRequest, tooLongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLongIdentifier.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"identifier\":\"a@b.c\"}")]
    [InlineData("khong-phai-json")]
    public async Task BR_45_Login_MissingFieldsOrMalformedBody_Returns400ApiError(string body)
    {
        var response = await _client.PostAsync("/api/auth/login", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await response.Content.ReadFromJsonAsync<ApiError>(Web));
    }

    // ---------- Rate limit (BR-28: chống dò mật khẩu) ----------

    [Fact]
    public async Task BR_28_Login_ExceedingRateLimit_Returns429ApiErrorWithRetryAfter()
    {
        var user = await AddUserAsync();
        var limited = ClientWithRateLimit(_factory, permit: 2);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(limited, user.Email, "sai")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(limited, user.Email, "sai")).StatusCode);
        var third = await Post(limited, user.Email, "sai");

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.Contains("Retry-After"));
        Assert.Equal(429, (await third.Content.ReadFromJsonAsync<ApiError>(Web))!.Status);
        // Lần bị chặn không chạm tới DB: bộ đếm chỉ có 2.
        Assert.Equal(2, (await ReloadAsync(user.UserId)).FailedLoginCount);
    }

    // ---------- Tranh chấp (CLAUDE.md §1) ----------

    [Fact]
    public async Task BR_28_BR_38_Login_ConcurrentWrongAttempts_LockExactlyOnce_NoLostCounterUpdates()
    {
        var user = await AddUserAsync();
        await AddUserAsync(UserRole.Admin);

        var responses = await Concurrent.SendTogetherAsync(
            Enumerable.Range(0, 10).Select<int, Func<Task<HttpResponseMessage>>>(_ => () => LoginAsync(user.Email, "sai")).ToArray());

        // Mọi lần sai đều là 401 (D-34), kể cả 5 lần đến sau khi tài khoản đã Locked; không lần nào lỗi 500.
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));

        var after = await ReloadAsync(user.UserId);
        Assert.Equal(UserStatus.Locked, after.Status);
        Assert.Equal(5, after.FailedLoginCount); // đúng 5 lần được tính, 5 lần sau khi khóa không tính

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Single(await db.AuditLogs.Where(a => a.Action == AuditActions.AccountLocked).ToListAsync());
        Assert.Single(await db.Notifications.ToListAsync()); // đúng một Admin, một lần

        // Sau khi khóa, chính chủ nhập đúng mật khẩu mới nhận 403 ACCOUNT_LOCKED.
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(user.Email, Password)).StatusCode);
    }

    [Fact]
    public async Task BR_28_BR_38_Login_ConcurrentCorrectAndWrongAttempts_NeverCorruptCounter()
    {
        var user = await AddUserAsync();

        var responses = await Concurrent.SendTogetherAsync(
            () => LoginAsync(user.Email, "sai"),
            () => LoginAsync(user.Email, Password),
            () => LoginAsync(user.Email, "sai"),
            () => LoginAsync(user.Email, Password));

        Assert.DoesNotContain(responses, r => (int)r.StatusCode >= 500);
        Assert.Equal(2, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var after = await ReloadAsync(user.UserId);
        Assert.Equal(UserStatus.Active, after.Status);
        // Bộ đếm là kết quả của một thứ tự tuần tự nào đó: 0 (sai trước, đúng sau) đến 1.
        Assert.InRange(after.FailedLoginCount, 0, 2);
    }

    // ---------- Hỗ trợ ----------

    private static HttpClient ClientWithRateLimit(PostgresApiFactory factory, int permit)
        => factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:PublicAuth:PermitLimit"] = permit.ToString(),
                ["RateLimiting:PublicAuth:WindowSeconds"] = "60"
            }))).CreateClient();

    private Task<HttpResponseMessage> LoginAsync(string identifier, string password) => Post(_client, identifier, password);

    private static Task<HttpResponseMessage> Post(HttpClient client, string identifier, string password)
        => client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Identifier = identifier, Password = password }, Web);

    private async Task<User> AddUserAsync(
        UserRole role = UserRole.Reader, UserStatus status = UserStatus.Active, string? passwordHash = null,
        string? userCode = null)
    {
        var user = Seed.NewUser(role);
        if (userCode is not null)
            user.UserCode = userCode;
        user.PasswordHash = passwordHash ?? BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4);
        user.Status = status;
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

    private static async Task AssertInvalidCredentialsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(401, error.Status);
        Assert.Equal(ApiErrorCodes.InvalidCredentials, error.Code);
        Assert.Equal("Tên đăng nhập hoặc mật khẩu không chính xác", error.Message);
    }
}
