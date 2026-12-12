using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Security;

/// <summary>
/// Ngày 10 (Role B), nửa còn lại của ma trận 401/403: vai trò <b>được phép</b> gọi từng endpoint thì không bị chặn ở lớp
/// xác thực/phân quyền (không 401, không 403), và với thân rỗng hoặc id không tồn tại thì endpoint trả lỗi có kiểm soát
/// (4xx), không 5xx. Chạy trên PostgreSQL thật vì hook D-27 đọc <c>users</c> và controller chạm DB.
/// Một DB dùng chung cho cả lớp: các request chỉ dùng id không tồn tại hoặc thân rỗng nên không ghi dữ liệu.
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class EndpointAuthorizationAllowedRoleTests(PostgresFixture postgres, EndpointAuthorizationAllowedRoleTests.SharedDb shared)
    : IClassFixture<EndpointAuthorizationAllowedRoleTests.SharedDb>
{
    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.AllowedPairs), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_32_EveryProtectedEndpoint_AllowedRole_PassesAuthorization_AndDoesNotFail5xx(EndpointCase endpoint, UserRole role)
    {
        if (!endpoint.ProbeAllowed)
            return; // xem chú thích của endpoint trong ma trận

        await shared.EnsureAsync(postgres);
        var client = shared.Factory.CreateClient();

        var response = await client.SendAsync(endpoint.Request(TestTokens.For(role, shared.UserIdOf(role))));
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden),
            $"{endpoint} với vai trò {role} bị chặn: {(int)response.StatusCode} {body}");
        Assert.True((int)response.StatusCode < 500, $"{endpoint} với vai trò {role} trả {(int)response.StatusCode}: {body}");
    }

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.PublicCases), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_41_PublicEndpoint_WithoutToken_IsNotRejectedByAuth_Returns400(EndpointCase endpoint)
    {
        await shared.EnsureAsync(postgres);

        var response = await shared.Factory.CreateClient().SendAsync(endpoint.Request(token: null));

        if (!endpoint.HasBody)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return;
        }

        // Thân "{}" thiếu trường bắt buộc: phải tới bước kiểm dữ liệu (400 + FieldErrors), không bị chặn ở xác thực.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiError>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotEmpty(error.FieldErrors!);
    }

    /// <summary>DB, host và một tài khoản Active cho mỗi vai trò, tạo một lần cho cả lớp.</summary>
    public sealed class SharedDb : IAsyncLifetime
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly Dictionary<UserRole, int> _users = [];
        private PostgresApiFactory? _factory;

        public PostgresApiFactory Factory => _factory ?? throw new InvalidOperationException("Gọi EnsureAsync trước.");

        public int UserIdOf(UserRole role) => _users[role];

        public async Task EnsureAsync(PostgresFixture postgres)
        {
            if (_factory is not null)
                return;

            await _gate.WaitAsync();
            try
            {
                if (_factory is not null)
                    return;

                var connectionString = await postgres.CreateMigratedDatabaseAsync();
                await using (var db = PostgresFixture.NewContext(connectionString))
                {
                    foreach (var role in Enum.GetValues<UserRole>())
                    {
                        User user = await Seed.AddUserAsync(db, role);
                        _users[role] = (int)user.UserId;
                    }
                }

                _factory = new PostgresApiFactory(connectionString);
            }
            finally
            {
                _gate.Release();
            }
        }

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync()
        {
            if (_factory is not null)
                await _factory.DisposeAsync();
            _gate.Dispose();
        }
    }
}
