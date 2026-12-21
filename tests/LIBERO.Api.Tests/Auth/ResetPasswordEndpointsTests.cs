using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using LIBERO.Api.Accounts;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-104 (12/12): kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/auth/verify-otp</c> (#4)
/// và <c>POST /api/auth/reset-password</c> (#5) — UC-03, FR-AUTH-07, BR-31, BR-36, D-11, D-31, D-34.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class ResetPasswordEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _client = ClientWithRateLimit(permit: 10_000);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private const string InitialPassword = "MatKhauCu@123";

    [Fact]
    public async Task FR_AUTH_07_BR_31_BR_36_VerifyAndResetPassword_FullFlow_ConsumesOtpOnce_UpdatesPassword_AndWritesAudit()
    {
        var user = await AddUserAsync();
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        // #4: OTP hợp lệ → 200 rỗng, KHÔNG tiêu thụ OTP
        var verify = await VerifyAsync(user.Email, otp);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        Assert.Equal(string.Empty, await verify.Content.ReadAsStringAsync());

        await using (var dbCheck = PostgresFixture.NewContext(_connectionString))
        {
            var otpBeforeReset = await dbCheck.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
            Assert.Null(otpBeforeReset.ConsumedAt);
            Assert.Equal(0, otpBeforeReset.Attempts);
        }

        // #5: Đặt lại mật khẩu với OTP đã xác thực → 200 rỗng, tiêu thụ OTP và ghi Audit
        var newPassword = "MatKhauMoi@2026";
        var reset = await ResetAsync(user.Email, otp, newPassword);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(string.Empty, await reset.Content.ReadAsStringAsync());

        await using (var dbAfter = PostgresFixture.NewContext(_connectionString))
        {
            var otpAfter = await dbAfter.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
            Assert.NotNull(otpAfter.ConsumedAt);

            var updatedUser = await dbAfter.Users.AsNoTracking().SingleAsync(u => u.UserId == user.UserId);
            Assert.NotEqual(user.PasswordHash, updatedUser.PasswordHash);

            var audit = await dbAfter.AuditLogs.AsNoTracking()
                .SingleAsync(a => a.UserId == user.UserId && a.Action == AuditActions.PasswordReset);
            Assert.Equal("User", audit.EntityType);
            Assert.Equal(user.UserCode, audit.EntityId);
            Assert.DoesNotContain(otp, audit.Details ?? string.Empty);
            Assert.DoesNotContain(newPassword, audit.Details ?? string.Empty);
        }

        // Đăng nhập mật khẩu cũ thất bại, mật khẩu mới thành công
        var oldLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = user.Email, Password = InitialPassword }, Web);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = user.Email, Password = newPassword }, Web);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        // OTP đã dùng không thể verify hoặc reset lại
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, otp));
        await AssertInvalidOtpAsync(await ResetAsync(user.Email, otp, "MatKhauKhac@123"));
    }

    [Fact]
    public async Task FR_AUTH_07_VerifyAndResetPassword_EmailIsTrimmedAndCaseInsensitive()
    {
        var user = await AddUserAsync();
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        var verify = await VerifyAsync("  " + user.Email.ToUpperInvariant() + " ", otp);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        var reset = await ResetAsync(" " + user.Email.ToUpperInvariant() + "  ", otp, "MatKhauMoi@2026");
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
    }

    [Fact]
    public async Task BR_31_FiveWrongAttemptsAcrossVerifyAndReset_InvalidatesOtp()
    {
        var user = await AddUserAsync();
        var realOtp = await RequestOtpFromOutboxAsync(user.Email);
        var wrongOtp = realOtp == "000000" ? "111111" : "000000";

        // 4 lần sai (kết hợp cả #4 và #5): vẫn còn cơ hội ở lần thứ 5
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, wrongOtp));
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, wrongOtp));
        await AssertInvalidOtpAsync(await ResetAsync(user.Email, wrongOtp, "MatKhauMoi@2026"));
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, wrongOtp));

        await using (var dbMid = PostgresFixture.NewContext(_connectionString))
        {
            var mid = await dbMid.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
            Assert.Equal(4, mid.Attempts);
            Assert.Null(mid.ConsumedAt);
        }

        // Lần sai thứ 5 → vô hiệu hóa OTP ngay
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, wrongOtp));

        await using (var dbLocked = PostgresFixture.NewContext(_connectionString))
        {
            var locked = await dbLocked.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
            Assert.Equal(5, locked.Attempts);
            Assert.NotNull(locked.ConsumedAt);
        }

        // Nhập đúng OTP thật sau lần sai thứ 5 vẫn bị từ chối
        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, realOtp));
        await AssertInvalidOtpAsync(await ResetAsync(user.Email, realOtp, "MatKhauMoi@2026"));
    }

    [Fact]
    public async Task FR_AUTH_07_BR_31_AC_09_NewOtpAfterFifthWrongAttempt_Verifies_OldOtpStaysRejected()
    {
        // TC-AUTH-003: sau khi OTP bị vô hiệu ở lần sai thứ 5, yêu cầu OTP mới phải dùng được; OTP cũ vẫn bị từ chối.
        var user = await AddUserAsync();
        var oldOtp = await RequestOtpFromOutboxAsync(user.Email);
        var wrongOtp = oldOtp == "000000" ? "111111" : "000000";
        for (var i = 0; i < 5; i++)
            await AssertInvalidOtpAsync(await VerifyAsync(user.Email, wrongOtp));

        var newOtp = await RequestOtpFromOutboxAsync(user.Email);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var otps = await db.PasswordResetOtps.AsNoTracking().Where(o => o.UserId == user.UserId).ToListAsync();
            Assert.Equal(2, otps.Count);
            Assert.Single(otps, o => o.ConsumedAt is null && o.Attempts == 0);
        }

        if (newOtp != oldOtp) // trùng ngẫu nhiên 1/10^6 thì OTP cũ chính là OTP mới hợp lệ
            await AssertInvalidOtpAsync(await VerifyAsync(user.Email, oldOtp));

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(user.Email, newOtp)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(user.Email, newOtp, "MatKhauMoi@2026")).StatusCode);
    }

    [Fact]
    public async Task BR_31_ExpiredOtp_Returns400InvalidOtp_AndDoesNotConsumeOrChangePassword()
    {
        var user = await AddUserAsync();
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        await using (var db = PostgresFixture.NewContext(_connectionString))
        {
            var row = await db.PasswordResetOtps.SingleAsync(o => o.UserId == user.UserId);
            row.CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-6);
            row.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        await AssertInvalidOtpAsync(await VerifyAsync(user.Email, otp));
        await AssertInvalidOtpAsync(await ResetAsync(user.Email, otp, "MatKhauMoi@2026"));
    }

    [Fact]
    public async Task BR_31_UnknownEmailOrMissingOtp_Returns400InvalidOtp()
    {
        await AssertInvalidOtpAsync(await VerifyAsync("khong.ton.tai@test.local", "123456"));
        await AssertInvalidOtpAsync(await ResetAsync("khong.ton.tai@test.local", "123456", "MatKhauMoi@2026"));

        var userWithoutOtp = await AddUserAsync();
        await AssertInvalidOtpAsync(await VerifyAsync(userWithoutOtp.Email, "123456"));
        await AssertInvalidOtpAsync(await ResetAsync(userWithoutOtp.Email, "123456", "MatKhauMoi@2026"));
    }

    [Fact]
    public async Task D_34_LockedAccount_CanResetPassword_ButStillBlockedOnLogin()
    {
        var user = await AddUserAsync(UserStatus.Locked);
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(user.Email, otp)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(user.Email, otp, "MatKhauMoi@2026")).StatusCode);

        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = user.Email, Password = "MatKhauMoi@2026" }, Web);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        var err = await login.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, err?.Code);
    }

    [Fact]
    public async Task BR_45_InvalidFormatInputs_Return400ValidationFailed_WithoutConsumingOtpAttempts()
    {
        var user = await AddUserAsync();
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        await AssertValidationAsync(await VerifyAsync("email-sai", otp), nameof(VerifyOtpRequest.Email));
        await AssertValidationAsync(await VerifyAsync(user.Email, "12abc6"), nameof(VerifyOtpRequest.Otp));
        await AssertValidationAsync(await VerifyAsync(user.Email, ""), nameof(VerifyOtpRequest.Otp));
        await AssertValidationAsync(await ResetAsync(user.Email, otp, "ngan"), nameof(ResetPasswordRequest.NewPassword));
        await AssertValidationAsync(await ResetAsync(user.Email, "123", "MatKhauMoi@2026"), nameof(ResetPasswordRequest.Otp));

        await using var db = PostgresFixture.NewContext(_connectionString);
        var row = await db.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
        Assert.Equal(0, row.Attempts);
        Assert.Null(row.ConsumedAt);
    }

    [Fact]
    public async Task BR_31_ConcurrentResetPasswordWithSameOtp_ExactlyOneSucceeds()
    {
        var user = await AddUserAsync();
        var otp = await RequestOtpFromOutboxAsync(user.Email);

        var results = await Concurrent.RunTogetherAsync(
            () => ResetAsync(user.Email, otp, "MatKhauA@2026"),
            () => ResetAsync(user.Email, otp, "MatKhauB@2026"));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        var failed = Assert.Single(results, r => r.StatusCode == HttpStatusCode.BadRequest);
        await AssertInvalidOtpAsync(failed);

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.UserId == user.UserId && a.Action == AuditActions.PasswordReset));
    }

    [Fact]
    public async Task D_31_VerifyAndReset_ExceedingRateLimit_Returns429WithRetryAfter()
    {
        var limited = ClientWithRateLimit(permit: 2);

        await limited.PostAsJsonAsync("/api/auth/verify-otp", new VerifyOtpRequest { Email = "a@b.vn", Otp = "123456" }, Web);
        await limited.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest { Email = "a@b.vn", Otp = "123456", NewPassword = "MatKhauMoi@2026" }, Web);

        var blocked = await limited.PostAsJsonAsync("/api/auth/verify-otp",
            new VerifyOtpRequest { Email = "a@b.vn", Otp = "123456" }, Web);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        var err = await blocked.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.Equal(429, err?.Status);
        Assert.True(blocked.Headers.TryGetValues("Retry-After", out _));
    }

    private HttpClient ClientWithRateLimit(int permit)
        => _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:PublicAuth:PermitLimit"] = permit.ToString(),
                ["RateLimiting:PublicAuth:WindowSeconds"] = "60"
            }))).CreateClient();

    private async Task<string> RequestOtpFromOutboxAsync(string email)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = email }, Web);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var outbox = await db.EmailOutbox.AsNoTracking()
            .Where(e => e.ToAddress == email)
            .OrderByDescending(e => e.EmailId)
            .FirstAsync();
        var match = Regex.Match(outbox.Body ?? string.Empty, @"\b(\d{6})\b");
        Assert.True(match.Success);
        return match.Groups[1].Value;
    }

    private Task<HttpResponseMessage> VerifyAsync(string email, string otp)
        => _client.PostAsJsonAsync("/api/auth/verify-otp", new VerifyOtpRequest { Email = email, Otp = otp }, Web);

    private Task<HttpResponseMessage> ResetAsync(string email, string otp, string newPassword)
        => _client.PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest { Email = email, Otp = otp, NewPassword = newPassword }, Web);

    private async Task<User> AddUserAsync(UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser();
        user.PasswordHash = PasswordHashing.Hash(InitialPassword);
        if (status == UserStatus.Locked)
        {
            user.Status = UserStatus.Locked;
            user.LockReason = "Khóa thử nghiệm";
            user.LockedAt = DateTimeOffset.UtcNow;
        }
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task AssertInvalidOtpAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(400, error!.Status);
        Assert.Equal(ApiErrorCodes.InvalidOtp, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(VerifyOtpRequest.Otp)));
    }

    private static async Task AssertValidationAsync(HttpResponseMessage response, string expectedField)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(400, error!.Status);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors!.ContainsKey(expectedField), $"Thiếu FieldErrors.{expectedField}");
    }
}
