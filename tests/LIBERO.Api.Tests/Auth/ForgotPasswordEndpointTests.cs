using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using LIBERO.Api.Accounts;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-104 (11/12): kiểm thử tích hợp trên PostgreSQL thật cho <c>POST /api/auth/forgot-password</c>
/// (CONTRACT_MAPPING #3, UC-03, FR-AUTH-07, BR-31, D-29, D-31, D-34).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class ForgotPasswordEndpointTests(PostgresFixture postgres) : IAsyncLifetime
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

    // ---------- Happy path ----------

    [Fact]
    public async Task FR_AUTH_07_BR_31_ForgotPassword_ExistingEmail_ReturnsEmpty200_StoresHashedOtpWith5MinTtl_AndQueuesOutboxEmail()
    {
        var user = await AddUserAsync();

        var response = await PostAsync(user.Email);
        var rawResponse = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(string.Empty, rawResponse);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var otpRow = await db.PasswordResetOtps.AsNoTracking().SingleAsync(o => o.UserId == user.UserId);
        Assert.StartsWith("$2", otpRow.OtpHash);
        Assert.Equal(TimeSpan.FromMinutes(5), otpRow.ExpiresAt - otpRow.CreatedAt);
        Assert.Equal(0, otpRow.Attempts);
        Assert.Null(otpRow.ConsumedAt);

        var outbox = await db.EmailOutbox.AsNoTracking().SingleAsync(e => e.UserId == user.UserId);
        Assert.Equal(EmailStatus.Pending, outbox.Status);
        Assert.Equal(user.Email, outbox.ToAddress);
        Assert.Equal(PasswordResetRules.OtpEmailSubject, outbox.Subject);
        Assert.NotNull(outbox.Body);

        var match = Regex.Match(outbox.Body!, @"\b(\d{6})\b");
        Assert.True(match.Success, $"Body email không chứa OTP 6 chữ số: {outbox.Body}");
        Assert.True(PasswordResetRules.VerifyOtpHash(match.Groups[1].Value, otpRow.OtpHash));
    }

    [Fact]
    public async Task FR_AUTH_07_ForgotPassword_EmailIsTrimmedAndCaseInsensitive()
    {
        var user = await AddUserAsync();

        var response = await PostAsync("  " + user.Email.ToUpperInvariant() + " ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(1, await db.PasswordResetOtps.CountAsync(o => o.UserId == user.UserId && o.ConsumedAt == null));
    }

    [Fact]
    public async Task BR_31_ForgotPassword_Reissuing_InvalidatesPreviousOutstandingOtp()
    {
        var user = await AddUserAsync();

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(user.Email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(user.Email)).StatusCode);

        await using var db = PostgresFixture.NewContext(_connectionString);
        var rows = await db.PasswordResetOtps.AsNoTracking()
            .Where(o => o.UserId == user.UserId)
            .OrderBy(o => o.OtpId)
            .ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.NotNull(rows[0].ConsumedAt);
        Assert.Null(rows[1].ConsumedAt);
        Assert.Equal(2, await db.EmailOutbox.CountAsync(e => e.UserId == user.UserId));
    }

    [Fact]
    public async Task BR_31_ForgotPassword_ConcurrentRequestsForSameUser_BothSucceedAndKeepSingleOutstandingOtp()
    {
        var user = await AddUserAsync();

        var results = await Concurrent.RunTogetherAsync(
            () => PostAsync(user.Email),
            () => PostAsync(user.Email));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        await using var db = PostgresFixture.NewContext(_connectionString);
        var rows = await db.PasswordResetOtps.AsNoTracking().Where(o => o.UserId == user.UserId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, r => r.ConsumedAt is null);
    }

    [Fact]
    public async Task D_34_ForgotPassword_LockedAccount_DoesNotReturn403AccountLocked()
    {
        var user = await AddUserAsync(UserStatus.Locked);

        var response = await PostAsync(user.Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Lỗi 404, 400, 429 ----------

    [Fact]
    public async Task UC_03_ForgotPassword_UnknownEmail_Returns404()
    {
        var response = await PostAsync("khong.ton.tai@test.local");

        var error = await AssertErrorAsync(response, HttpStatusCode.NotFound);
        Assert.Equal(PasswordResetRules.EmailNotFoundMessage, error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("khong-phai-email")]
    [InlineData("email@")]
    public async Task BR_45_ForgotPassword_InvalidEmail_Returns400WithFieldError(string invalidEmail)
    {
        var response = await PostAsync(invalidEmail);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(ForgotPasswordRequest.Email)));
    }

    [Fact]
    public async Task BR_45_ForgotPassword_EmailOverMaxLength_Returns400WithFieldError()
    {
        var tooLong = new string('a', ValidationLimits.EmailMaxLength) + "@x.com";

        var response = await PostAsync(tooLong);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(ForgotPasswordRequest.Email)));
    }

    [Fact]
    public async Task D_31_ForgotPassword_ExceedingRateLimit_Returns429WithRetryAfter()
    {
        var user = await AddUserAsync();
        var limited = ClientWithRateLimit(permit: 2);

        Assert.Equal(HttpStatusCode.OK, (await limited.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = user.Email }, Web)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await limited.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = user.Email }, Web)).StatusCode);

        var blocked = await limited.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = user.Email }, Web);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        var error = await blocked.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal(429, error!.Status);
        Assert.Null(error.Code);
        Assert.True(blocked.Headers.TryGetValues("Retry-After", out _));
    }

    // ---------- Hỗ trợ ----------

    private HttpClient ClientWithRateLimit(int permit)
        => _factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:PublicAuth:PermitLimit"] = permit.ToString(),
                ["RateLimiting:PublicAuth:WindowSeconds"] = "60"
            }))).CreateClient();

    private Task<HttpResponseMessage> PostAsync(string email)
        => _client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = email }, Web);

    private async Task<User> AddUserAsync(UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser();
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

    private static async Task<ApiError> AssertErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        Assert.Equal((int)expected, error!.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        return error;
    }
}
