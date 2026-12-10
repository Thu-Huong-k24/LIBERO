using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Security;

/// <summary>
/// Ngày 10 (Role B): rà 401/403 cho <b>từng</b> endpoint đã triển khai, theo ma trận <see cref="EndpointAuthorizationMatrix"/>
/// (BR-32 phân quyền theo vai trò, BR-41 thiếu token → 401, BR-42 sai vai trò → 403, D-27 tài khoản bị khóa → 403 ACCOUNT_LOCKED).
/// Chạy trên <see cref="ApiFactory"/> (không DB): xác thực và phân quyền chạy trước controller nên không cần dữ liệu.
/// Phần "vai trò đúng thì qua được lớp phân quyền" cần DB thật, ở <see cref="EndpointAuthorizationAllowedRoleTests"/>.
/// </summary>
public class EndpointAuthorizationMatrixTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Id riêng cho tài khoản "bị khóa", không đụng tài khoản mặc định (userId 1) của các test khác cùng factory.</summary>
    private const int LockedUserId = 9_001;

    private readonly HttpClient _client = factory.CreateClient();

    // ---------- Ma trận đủ và khớp hợp đồng ----------

    [Fact]
    public void BR_32_Matrix_CoversEveryControllerEndpoint_AndNothingElse()
    {
        var actual = ControllerEndpointKeys();
        var matrix = EndpointAuthorizationMatrix.Endpoints.Select(e => e.Key).ToList();

        Assert.Equal(matrix.Count, matrix.Distinct().Count());
        Assert.Empty(actual.Except(matrix)); // endpoint có trong API nhưng chưa được rà 401/403
        Assert.Empty(matrix.Except(actual)); // ma trận ghi endpoint không còn tồn tại
    }

    [Fact]
    public void BR_32_Matrix_MatchesContractMappingRoutesAndRoles()
    {
        var mapping = ContractMappingTable.Load();

        foreach (var endpoint in EndpointAuthorizationMatrix.Endpoints)
        {
            Assert.True(mapping.TryGetValue(endpoint.No, out var row), $"CONTRACT_MAPPING không có dòng #{endpoint.No}.");
            Assert.Equal(row.Key, endpoint.Key);
            Assert.True(row.Roles.ToHashSet().SetEquals(endpoint.Roles),
                $"{endpoint}: CONTRACT_MAPPING ghi quyền [{string.Join(", ", row.Roles)}], ma trận ghi [{string.Join(", ", endpoint.Roles)}].");
        }
    }

    [Fact]
    public void BR_32_ContractMapping_ImplementedStatus_MatchesEndpointsInApi()
    {
        var mapping = ContractMappingTable.Load();
        var inApi = EndpointAuthorizationMatrix.Endpoints.Select(e => e.No).ToHashSet();

        var markedButMissing = mapping.Values.Where(r => r.Implemented && !inApi.Contains(r.No)).Select(r => r.No);
        var presentButNotMarked = mapping.Values.Where(r => !r.Implemented && inApi.Contains(r.No)).Select(r => r.No);

        Assert.Empty(markedButMissing);     // ghi "Đã triển khai" nhưng API không có endpoint
        Assert.Empty(presentButNotMarked);  // API đã có endpoint (và test) nhưng mapping còn ghi "Chưa triển khai"
    }

    // ---------- 401: không token ----------

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.ProtectedCases), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_41_EveryProtectedEndpoint_WithoutToken_Returns401(EndpointCase endpoint)
    {
        var response = await _client.SendAsync(endpoint.Request(token: null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(401, (await Error(response)).Status);
    }

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.ProtectedCases), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_41_EveryProtectedEndpoint_TokenSignedWithOtherKey_Returns401(EndpointCase endpoint)
    {
        var forged = TestTokens.For(endpoint.Roles[0], key: "khoa-gia-mao-khong-phai-cua-server-0123456789-abcdefghij-0123456789");

        var response = await _client.SendAsync(endpoint.Request(forged));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.ProtectedCases), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_41_EveryProtectedEndpoint_ExpiredToken_Returns401(EndpointCase endpoint)
    {
        var expired = TestTokens.For(endpoint.Roles[0], minutes: 1, now: DateTimeOffset.UtcNow.AddHours(-1));

        var response = await _client.SendAsync(endpoint.Request(expired));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- 403: sai vai trò ----------

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.ForbiddenPairs), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_32_BR_42_EveryProtectedEndpoint_WrongRole_Returns403(EndpointCase endpoint, UserRole role)
    {
        var response = await _client.SendAsync(endpoint.Request(TestTokens.For(role)));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await Error(response);
        Assert.Equal(403, error.Status);
        Assert.NotEqual(ApiErrorCodes.AccountLocked, error.Code); // sai vai trò khác tài khoản bị khóa
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    // ---------- 403 ACCOUNT_LOCKED: đúng vai trò nhưng tài khoản bị khóa ----------

    [Theory]
    [MemberData(nameof(EndpointAuthorizationMatrix.AllowedPairs), MemberType = typeof(EndpointAuthorizationMatrix))]
    public async Task BR_29_D_27_EveryProtectedEndpoint_LockedAccountWithAllowedRole_Returns403AccountLocked(EndpointCase endpoint, UserRole role)
    {
        factory.AccountStatus.Set(LockedUserId, UserStatus.Locked);

        var response = await _client.SendAsync(endpoint.Request(TestTokens.For(role, LockedUserId)));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await Error(response)).Code);
    }

    private HashSet<string> ControllerEndpointKeys()
    {
        var apiAssembly = typeof(Program).Assembly;
        var source = factory.Services.GetRequiredService<EndpointDataSource>();

        return source.Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly == apiAssembly)
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                .Select(m => EndpointAuthorizationMatrix.Key(m, e.RoutePattern.RawText ?? "")))
            .ToHashSet();
    }

    private static async Task<ApiError> Error(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
}

/// <summary>Đọc bảng §1 của <c>docs/api-contracts/CONTRACT_MAPPING.md</c> (được chép vào thư mục output khi build test).</summary>
internal static class ContractMappingTable
{
    internal sealed record Row(int No, string Key, UserRole[] Roles, bool Implemented);

    public static IReadOnlyDictionary<int, Row> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Contracts", "CONTRACT_MAPPING.md");
        var rows = new Dictionary<int, Row>();

        foreach (var line in File.ReadLines(path))
        {
            var cells = line.Split('|').Select(c => c.Trim()).ToArray();
            // | # | Method | Route | Quyền | … | Trạng thái BE | …  (cột Request của #18 có thêm "|", nên tìm trạng thái theo nội dung)
            if (cells.Length < 6 || !int.TryParse(cells[1], out var no) || cells[2] is not ("GET" or "POST" or "PUT" or "DELETE"))
                continue;

            var status = cells.FirstOrDefault(c => c is "Đã triển khai" or "Chưa triển khai")
                         ?? throw new InvalidDataException($"CONTRACT_MAPPING #{no}: không thấy cột Trạng thái BE.");
            rows[no] = new Row(no, EndpointAuthorizationMatrix.Key(cells[2], cells[3]), ParseRoles(no, cells[4]), status == "Đã triển khai");
        }

        if (rows.Count == 0)
            throw new InvalidDataException("Không đọc được dòng endpoint nào từ CONTRACT_MAPPING.md.");
        return rows;
    }

    private static UserRole[] ParseRoles(int no, string cell) => cell switch
    {
        "Public" => [],
        "All" => [UserRole.Reader, UserRole.Librarian, UserRole.Admin],
        _ => cell.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(r => Enum.TryParse<UserRole>(r, out var role)
                ? role
                : throw new InvalidDataException($"CONTRACT_MAPPING #{no}: vai trò lạ '{r}'."))
            .ToArray()
    };
}
