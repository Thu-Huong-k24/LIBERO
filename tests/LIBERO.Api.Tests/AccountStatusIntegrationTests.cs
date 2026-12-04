using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests;

/// <summary>
/// BE-003/BE-005: hook D-27 đọc <c>users.status</c> thật trên PostgreSQL, qua host HTTP đầy đủ
/// (<see cref="PostgresApiFactory"/>): JWT thật → middleware → DB → ApiError. Cần Docker.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AccountStatusIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<int> AddUserAsync(UserRole role = UserRole.Reader, bool locked = false)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        if (locked)
        {
            user.Status = UserStatus.Locked;
            user.LockReason = "Vi phạm nội quy";
            user.LockedAt = DateTimeOffset.UtcNow;
        }

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return checked((int)user.UserId);
    }

    private async Task SetStatusAsync(int userId, UserStatus status)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        user.Status = status;
        user.LockReason = status == UserStatus.Locked ? "Khóa thử" : null;
        user.LockedAt = status == UserStatus.Locked ? DateTimeOffset.UtcNow : null;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task BE_003_D_27_ActiveUserInDatabase_IsIdentifiedFromToken()
    {
        var id = await AddUserAsync(UserRole.Librarian);

        var response = await _factory.CreateClient().AsRole(UserRole.Librarian, id).GetAsync("/_test/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<JsonElement>(Web);
        Assert.Equal(id, me.GetProperty("userId").GetInt32());
        Assert.Equal("Librarian", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task BE_003_D_27_LockedUserInDatabase_Gets403_AccountLocked()
    {
        var id = await AddUserAsync(locked: true);

        var response = await _factory.CreateClient().AsRole(UserRole.Reader, id).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BE_003_D_27_UserThatDoesNotExistInDatabase_Gets401()
    {
        var response = await _factory.CreateClient().AsRole(UserRole.Reader, 987_654).GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_28_LockingInDatabase_TakesEffectOnTheNextRequest_WithTheSameToken()
    {
        var id = await AddUserAsync();
        var client = _factory.CreateClient().AsRole(UserRole.Reader, id);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/reader")).StatusCode);

        await SetStatusAsync(id, UserStatus.Locked);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/_test/auth/reader")).StatusCode);

        await SetStatusAsync(id, UserStatus.Active);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_test/auth/reader")).StatusCode);
    }

    private async Task SetRoleAsync(int userId, UserRole role)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        user.Role = role;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task BE_003_BR_34_RoleChangedInDatabase_OldToken_Gets401_NewTokenWithNewRole_Works()
    {
        var id = await AddUserAsync(UserRole.Admin);
        var oldToken = _factory.CreateClient().AsRole(UserRole.Admin, id);

        Assert.Equal(HttpStatusCode.OK, (await oldToken.GetAsync("/_test/auth/admin")).StatusCode);

        await SetRoleAsync(id, UserRole.Reader);

        Assert.Equal(HttpStatusCode.Unauthorized, (await oldToken.GetAsync("/_test/auth/admin")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldToken.GetAsync("/_test/auth/any")).StatusCode);
        var renewed = _factory.CreateClient().AsRole(UserRole.Reader, id);
        Assert.Equal(HttpStatusCode.OK, (await renewed.GetAsync("/_test/auth/reader")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await renewed.GetAsync("/_test/auth/admin")).StatusCode); // đúng vai trò mới: bị chặn 403 như độc giả
    }

    [Fact]
    public async Task BE_003_BR_34_ForgedRoleClaim_ForARealUser_Gets401()
    {
        // Độc giả thật nhưng token (ký đúng khóa) khai Admin: không được qua dù chữ ký hợp lệ.
        var id = await AddUserAsync(UserRole.Reader);

        var response = await _factory.CreateClient().AsRole(UserRole.Admin, id).GetAsync("/_test/auth/admin");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BE_003_BR_32_ActiveUser_WithWrongRole_Gets403_WithoutAccountLockedCode()
    {
        var id = await AddUserAsync();

        var response = await _factory.CreateClient().AsRole(UserRole.Reader, id).GetAsync("/_test/auth/admin");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
        Assert.NotEqual(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BE_003_BR_41_NoToken_Gets401_ByThePostgresHost()
    {
        var response = await _factory.CreateClient().GetAsync("/_test/auth/any");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BE_005_ManyConcurrentAuthenticatedRequests_AllSucceed_WithoutExhaustingTheConnectionPool()
    {
        var id = await AddUserAsync();
        var client = _factory.CreateClient().AsRole(UserRole.Reader, id);

        var responses = await Concurrent.SendTogetherAsync(
            Enumerable.Range(0, 24).Select(_ => (Func<Task<HttpResponseMessage>>)(() => client.GetAsync("/_test/auth/me"))).ToArray());

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }
}
