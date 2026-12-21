using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Security;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using Microsoft.AspNetCore.Hosting;

namespace LIBERO.Api.Tests;

/// <summary>BE-003 (phần 1): JWT HS256 (sub, role, jti), 401/403 đúng BR-41/BR-42, policy theo vai trò (BR-32).</summary>
public class JwtAuthTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public JwtAuthTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<HttpResponseMessage> Send(string url, string? token)
        => await _client.SendAsync(TestTokens.Get(url, token));

    private static async Task<ApiError> Error(HttpResponseMessage r)
        => (await r.Content.ReadFromJsonAsync<ApiError>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;

    // ---- Phát token (D-A3) ----

    [Fact]
    public void BE_003_D_A3_Token_HasSubRoleJti_AndHs256()
    {
        var issued = TestTokens.Service(TestTokens.Options()).CreateAccessToken(42, UserRole.Librarian);

        var jwt = new JsonWebToken(issued.Token);
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal("42", jwt.GetClaim("sub").Value);
        Assert.Equal("Librarian", jwt.GetClaim("role").Value);
        Assert.Equal(issued.TokenId, jwt.GetClaim("jti").Value);
        Assert.Equal("LIBERO.Api", jwt.Issuer);
        Assert.Contains("LIBERO.Client", jwt.Audiences);
    }

    [Fact]
    public void BE_003_NFR_05_Token_DoesNotContainPersonalDataOrSecrets()
    {
        var token = TestTokens.For(UserRole.Reader, userId: 7);

        var claimTypes = new JsonWebToken(token).Claims.Select(c => c.Type).ToHashSet();
        Assert.Subset(new HashSet<string> { "sub", "role", "jti", "iss", "aud", "iat", "nbf", "exp" }, claimTypes);
    }

    [Fact]
    public void BE_003_D_A3_Token_DefaultLifetime_Is480Minutes()
    {
        var now = new DateTimeOffset(2026, 12, 7, 1, 0, 0, TimeSpan.Zero);
        var options = new JwtOptions { Key = ApiFactory.TestKey };

        var issued = TestTokens.Service(options, now).CreateAccessToken(1, UserRole.Reader);

        Assert.Equal(480, options.AccessTokenMinutes);
        Assert.Equal(now.AddMinutes(480), issued.ExpiresAt);
        Assert.Equal(now.AddMinutes(480).ToUnixTimeSeconds(), new DateTimeOffset(new JsonWebToken(issued.Token).ValidTo, TimeSpan.Zero).ToUnixTimeSeconds());
    }

    [Fact]
    public void BE_003_D_A3_Token_LifetimeComesFromConfiguration()
    {
        var now = new DateTimeOffset(2026, 12, 7, 1, 0, 0, TimeSpan.Zero);

        var issued = TestTokens.Service(TestTokens.Options(minutes: 15), now).CreateAccessToken(1, UserRole.Reader);

        Assert.Equal(now.AddMinutes(15), issued.ExpiresAt);
    }

    [Fact]
    public void BE_003_Token_EachIssue_HasUniqueJti()
    {
        var service = TestTokens.Service(TestTokens.Options());

        var a = service.CreateAccessToken(1, UserRole.Reader);
        var b = service.CreateAccessToken(1, UserRole.Reader);

        Assert.NotEqual(a.TokenId, b.TokenId);
    }

    // ---- Cấu hình bắt buộc đúng, không có key mặc định trong repo ----

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("qua-ngan", false)]
    [InlineData("0123456789012345678901234567890", false)]   // 31 byte
    [InlineData("01234567890123456789012345678901", true)]   // 32 byte
    public void BE_003_D_A3_JwtKey_MustBeAtLeast256Bits(string key, bool valid)
    {
        var result = new JwtOptionsValidator().Validate(null, new JwtOptions { Key = key });

        Assert.Equal(valid, result.Succeeded);
    }

    [Fact]
    public void BE_003_JwtOptions_MissingKey_FailureMessage_PointsToUserSecrets()
    {
        var result = new JwtOptionsValidator().Validate(null, new JwtOptions());

        Assert.False(result.Succeeded);
        Assert.Contains("user-secrets", string.Join(" ", result.Failures!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void BE_003_JwtOptions_NonPositiveLifetime_IsRejected(int minutes)
    {
        var result = new JwtOptionsValidator().Validate(null, new JwtOptions { Key = ApiFactory.TestKey, AccessTokenMinutes = minutes });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public void BE_003_NoJwtKey_ApplicationFailsToStart()
    {
        using var factory = new KeylessFactory();

        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("Jwt:Key", ex.ToString());
    }

    private sealed class KeylessFactory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = "" }));
        }
    }

    // ---- 401 (BR-41) ----

    [Fact]
    public async Task BE_003_BR_41_NoToken_Returns401_ApiError()
    {
        var response = await Send("/_test/auth/any", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(401, error.Status);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public async Task BE_003_BR_41_EndpointWithoutAttribute_RequiresToken_ByDefault()
    {
        var anonymous = await Send("/_test/auth/no-attribute", null);
        var authenticated = await Send("/_test/auth/no-attribute", TestTokens.For(UserRole.Reader));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_ExplicitAllowAnonymous_NeedsNoToken()
    {
        Assert.Equal(HttpStatusCode.OK, (await Send("/_test/anon", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send("/health", null)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_ExpiredToken_Returns401()
    {
        var issuedLongAgo = DateTimeOffset.UtcNow.AddHours(-10);
        var token = TestTokens.For(UserRole.Admin, minutes: 480, now: issuedLongAgo);

        var response = await Send("/_test/auth/any", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, (await Error(response)).Status);
    }

    [Fact]
    public async Task BE_003_BR_41_TokenJustExpired_BeyondClockSkew_Returns401()
    {
        // Hết hạn cách đây 1 phút, lớn hơn ClockSkew mặc định (5 giây).
        var token = TestTokens.For(UserRole.Admin, minutes: 480, now: DateTimeOffset.UtcNow.AddMinutes(-481));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", token)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_D_A3_TokenIssued479MinutesAgo_IsStillAccepted()
    {
        // TC-AUTH-004: biên trong của thời hạn 480 phút; cặp với TokenJustExpired_BeyondClockSkew (481 phút, TC-AUTH-005).
        var token = TestTokens.For(UserRole.Admin, minutes: 480, now: DateTimeOffset.UtcNow.AddMinutes(-479));

        Assert.Equal(HttpStatusCode.OK, (await Send("/_test/auth/any", token)).StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/refresh")]
    [InlineData("/api/auth/refresh-token")]
    [InlineData("/api/auth/token/refresh")]
    public async Task FR_AUTH_09_D_A3_RefreshTokenRoute_DoesNotExist_Returns404(string url)
    {
        // TC-AUTH-006: D-A3 không có refresh token; route không được tồn tại, kể cả khi gửi token hợp lệ.
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new { refreshToken = "x" })
        };
        request.Headers.Authorization = new("Bearer", TestTokens.For(UserRole.Reader));

        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_TokenSignedWithWrongKey_Returns401()
    {
        var token = TestTokens.For(UserRole.Admin, key: "khoa-khac-hoan-toan-khong-dung-0123456789");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", token)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_TamperedPayload_Returns401()
    {
        // Đổi vai trò trong payload (Reader → Admin) nhưng giữ nguyên chữ ký.
        var parts = TestTokens.For(UserRole.Reader).Split('.');
        var payload = System.Text.Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]));
        var forged = Base64UrlEncoder.Encode(payload.Replace("\"Reader\"", "\"Admin\""));
        var token = $"{parts[0]}.{forged}.{parts[2]}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/admin", token)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_GarbageToken_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", "khong.phai.jwt")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", "abc")).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_WrongIssuerOrAudience_Returns401()
    {
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(ApiFactory.TestKey));
        string Make(string issuer, string audience) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity([new("sub", "1"), new("role", "Admin"), new("jti", "x")]),
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", Make("ke-gia-mao", "LIBERO.Client"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", Make("LIBERO.Api", "he-thong-khac"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send("/_test/auth/any", Make("LIBERO.Api", "LIBERO.Client"))).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_OtherSigningAlgorithm_Hs512_Returns401()
    {
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(ApiFactory.TestKey));
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity([new("sub", "1"), new("role", "Admin"), new("jti", "x")]),
            Issuer = "LIBERO.Api",
            Audience = "LIBERO.Client",
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha512)
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", token)).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_41_UnsignedToken_AlgNone_Returns401()
    {
        string B64(string s) => Base64UrlEncoder.Encode(s);
        var token = $"{B64("""{"alg":"none","typ":"JWT"}""")}.{B64("""{"sub":"1","role":"Admin","jti":"x","iss":"LIBERO.Api","aud":"LIBERO.Client","exp":4102444800}""")}.";

        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", token)).StatusCode);
    }

    // ---- 403 và policy theo vai trò (BR-42, BR-32) ----

    [Theory]
    // endpoint, vai trò, mong đợi OK?
    [InlineData("reader", UserRole.Reader, true)]
    [InlineData("reader", UserRole.Librarian, false)]
    [InlineData("reader", UserRole.Admin, false)]
    [InlineData("librarian", UserRole.Reader, false)]
    [InlineData("librarian", UserRole.Librarian, true)]
    [InlineData("librarian", UserRole.Admin, false)]
    [InlineData("admin", UserRole.Reader, false)]
    [InlineData("admin", UserRole.Librarian, false)]
    [InlineData("admin", UserRole.Admin, true)]
    [InlineData("reader-or-librarian", UserRole.Reader, true)]
    [InlineData("reader-or-librarian", UserRole.Librarian, true)]
    [InlineData("reader-or-librarian", UserRole.Admin, false)]
    [InlineData("librarian-or-admin", UserRole.Reader, false)]
    [InlineData("librarian-or-admin", UserRole.Librarian, true)]
    [InlineData("librarian-or-admin", UserRole.Admin, true)]
    [InlineData("any", UserRole.Reader, true)]
    [InlineData("any", UserRole.Librarian, true)]
    [InlineData("any", UserRole.Admin, true)]
    public async Task BE_003_BR_32_BR_42_RolePolicy_AllowsOrForbids(string endpoint, UserRole role, bool allowed)
    {
        var response = await Send($"/_test/auth/{endpoint}", TestTokens.For(role));

        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden, response.StatusCode);
        if (!allowed)
        {
            var error = await Error(response);
            Assert.Equal(403, error.Status);
            Assert.False(string.IsNullOrWhiteSpace(error.Message));
        }
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("librarian")]
    [InlineData("admin")]
    [InlineData("reader-or-librarian")]
    [InlineData("librarian-or-admin")]
    [InlineData("any")]
    public async Task BE_003_BR_41_EveryRolePolicy_WithoutToken_Returns401_NotAnonymous(string endpoint)
    {
        var response = await Send($"/_test/auth/{endpoint}", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_32_BR_34_TokenWithUnknownRole_IsRejected_OnEveryRolePolicy()
    {
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(ApiFactory.TestKey));
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new System.Security.Claims.ClaimsIdentity([new("sub", "1"), new("role", "SuperAdmin"), new("jti", "x")]),
            Issuer = "LIBERO.Api",
            Audience = "LIBERO.Client",
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });

        // Trước hook BR-34 đây là 403 (policy không khớp role lạ). Giờ role trong token phải trùng users.role nên token này
        // bị chặn sớm hơn ở bước xác thực: 401 (không bao giờ 200). Chặt hơn, không yếu đi.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/any", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("/_test/auth/admin", token)).StatusCode);
    }

    // ---- Accessor người dùng hiện tại (NFR-06) ----

    [Theory]
    [InlineData(UserRole.Reader, 5)]
    [InlineData(UserRole.Librarian, 12)]
    [InlineData(UserRole.Admin, 99)]
    public async Task BE_003_NFR_06_CurrentUser_ComesFromJwt(UserRole role, int userId)
    {
        var response = await Send("/_test/auth/me", TestTokens.For(role, userId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(userId, body.GetProperty("userId").GetInt32());
        Assert.Equal(role.ToString(), body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task BE_003_NFR_06_CurrentUser_IgnoresUserIdInRequest()
    {
        var request = TestTokens.Get("/_test/auth/me?userId=1&UserId=1", TestTokens.For(UserRole.Reader, userId: 77));
        request.Headers.Add("X-User-Id", "1");

        var response = await _client.SendAsync(request);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(77, body.GetProperty("userId").GetInt32());
    }

    [Fact]
    public void BE_003_NFR_06_CurrentUser_WhenNotAuthenticated_Throws()
    {
        var accessor = new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };
        var user = new CurrentUser(accessor);

        Assert.False(user.IsAuthenticated);
        Assert.Throws<InvalidOperationException>(() => user.UserId);
        Assert.Throws<InvalidOperationException>(() => user.Role);
    }
}
