using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>
/// BE-003 (phần 2), D-27, BR-28, BR-41, BR-42: hook <c>OnTokenValidated</c> kiểm <c>UserStatus</c> ở mỗi request đã xác thực.
/// Dùng <see cref="FakeAccountStatusReader"/> nên không cần DB; bản dùng DB thật ở <c>AccountStatusIntegrationTests</c>.
/// Mỗi test dùng userId riêng vì <see cref="ApiFactory"/> (và reader giả) dùng chung trong cả lớp.
/// </summary>
public class AccountStatusGuardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static async Task<ApiError> ErrorOf(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;

    private HttpClient ClientFor(UserRole role, int userId) => factory.CreateClient().AsRole(role, userId);

    [Fact]
    public async Task BE_003_D_27_ActiveAccount_WithValidToken_IsAccepted()
    {
        var response = await ClientFor(UserRole.Reader, 101).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task BE_003_D_27_LockedAccount_Gets403_AccountLocked_WithVietnameseMessage()
    {
        factory.AccountStatus.Set(102, UserStatus.Locked);

        var response = await ClientFor(UserRole.Reader, 102).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await ErrorOf(response);
        Assert.Equal(403, error.Status);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
        Assert.Contains("bị khóa", error.Message);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData(UserRole.Reader, "reader")]
    [InlineData(UserRole.Reader, "admin")] // sai vai trò: khóa tài khoản được báo trước, không lộ là thiếu quyền
    [InlineData(UserRole.Librarian, "librarian")]
    [InlineData(UserRole.Admin, "admin")]
    public async Task BE_003_D_27_LockedAccount_IsRejectedOnEveryRoleEndpoint(UserRole role, string endpoint)
    {
        factory.AccountStatus.Set(103, UserStatus.Locked);

        var response = await ClientFor(role, 103).GetAsync($"/_test/auth/{endpoint}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(response)).Code);
    }

    [Fact]
    public async Task BE_003_BR_28_TokenIssuedBeforeLock_IsRejectedImmediately_AndAcceptedAgainAfterUnlock()
    {
        var client = ClientFor(UserRole.Librarian, 104); // cùng một token cho cả ba lần gọi

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/librarian")).StatusCode);

        factory.AccountStatus.Set(104, UserStatus.Locked);
        var locked = await client.GetAsync("/_test/auth/librarian");
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(locked)).Code);

        factory.AccountStatus.Set(104, UserStatus.Active);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/librarian")).StatusCode);
    }

    [Fact]
    public async Task BE_003_D_27_DeletedAccount_Gets401_NotLocked()
    {
        factory.AccountStatus.Set(105, null);

        var response = await ClientFor(UserRole.Reader, 105).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ErrorOf(response);
        Assert.Equal(401, error.Status);
        Assert.Null(error.Code);
    }

    [Fact]
    public async Task BE_003_BR_34_RoleChangedAfterTokenIssued_TokenWithOldRole_Gets401()
    {
        var client = ClientFor(UserRole.Admin, 110); // token mang Admin

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/admin")).StatusCode);

        factory.AccountStatus.SetRole(110, UserRole.Reader); // Admin hạ quyền người này xuống Reader
        var response = await client.GetAsync("/_test/auth/admin");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); // 401 để client đăng nhập lại và nhận token đúng vai trò
        var error = await ErrorOf(response);
        Assert.Equal(401, error.Status);
        Assert.Null(error.Code);
    }

    [Theory]
    [InlineData(UserRole.Admin, UserRole.Librarian)]
    [InlineData(UserRole.Librarian, UserRole.Reader)]
    [InlineData(UserRole.Reader, UserRole.Librarian)] // nâng quyền cũng làm token cũ hết hiệu lực, không chỉ hạ quyền
    [InlineData(UserRole.Reader, UserRole.Admin)]
    public async Task BE_003_BR_34_AnyRoleMismatchBetweenTokenAndDatabase_Gets401_OnEveryEndpoint(UserRole inToken, UserRole inDatabase)
    {
        factory.AccountStatus.SetRole(111, inDatabase);

        var response = await ClientFor(inToken, 111).GetAsync("/_test/auth/any"); // endpoint ai cũng vào được vẫn bị chặn

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_34_AfterRoleChange_NewTokenWithTheNewRole_IsAccepted()
    {
        factory.AccountStatus.SetRole(112, UserRole.Librarian);

        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientFor(UserRole.Reader, 112).GetAsync("/_test/auth/any")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(UserRole.Librarian, 112).GetAsync("/_test/auth/librarian")).StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_34_LockedAccount_WithRoleMismatch_ReportsLocked_NotUnauthorized()
    {
        factory.AccountStatus.Set(113, UserStatus.Locked);
        factory.AccountStatus.SetRole(113, UserRole.Reader);

        var response = await ClientFor(UserRole.Admin, 113).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(response)).Code);
    }

    [Fact]
    public async Task BE_003_BR_34_RoleMismatch_StillReachesPublicEndpoints()
    {
        factory.AccountStatus.SetRole(114, UserRole.Reader);

        Assert.Equal(HttpStatusCode.OK, (await ClientFor(UserRole.Admin, 114).GetAsync("/_test/anon")).StatusCode);
    }

    [Fact]
    public async Task BE_003_D_27_LockedAccount_StillReachesPublicEndpoints()
    {
        // Endpoint [AllowAnonymous] (đăng nhập, quên mật khẩu, giờ mở cửa…) không được chặn vì token cũ của tài khoản bị khóa.
        factory.AccountStatus.Set(106, UserStatus.Locked);
        var client = ClientFor(UserRole.Reader, 106);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/anon")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task BE_003_D_27_ExactlyOneStatusQueryPerAuthenticatedRequest()
    {
        var client = ClientFor(UserRole.Reader, 107);
        var before = factory.AccountStatus.Calls;

        await client.GetAsync("/_test/auth/any");
        await client.GetAsync("/_test/auth/any");
        await client.GetAsync("/_test/auth/me");

        Assert.Equal(3, factory.AccountStatus.Calls - before);
    }

    [Fact]
    public async Task BE_003_BR_41_NoTokenOrInvalidToken_NeverQueriesAccountStatus()
    {
        var before = factory.AccountStatus.Calls;

        var anonymous = await factory.CreateClient().GetAsync("/_test/auth/any");
        var tampered = factory.CreateClient();
        tampered.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.For(UserRole.Reader, 108)[..^3] + "abc");
        var forged = await tampered.GetAsync("/_test/auth/any");
        var wrongKey = factory.CreateClient();
        wrongKey.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.For(UserRole.Reader, 108, key: new string('k', 64)));
        var wrongKeyResponse = await wrongKey.GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKeyResponse.StatusCode);
        Assert.Equal(before, factory.AccountStatus.Calls); // không chạm DB với token không hợp lệ
    }

    [Fact]
    public async Task BE_003_D_27_WhenStatusCannotBeRead_FailsClosedWith500_AndLeaksNoDetail()
    {
        factory.AccountStatus.FailWith = new InvalidOperationException("SECRET connection=Host=db;Password=hunter2");
        try
        {
            var response = await ClientFor(UserRole.Reader, 109).GetAsync("/_test/auth/any");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode); // đóng: không cho qua khi không kiểm chứng được
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("hunter2", body);
            Assert.DoesNotContain("SECRET", body);
        }
        finally
        {
            factory.AccountStatus.FailWith = null;
        }
    }
}
