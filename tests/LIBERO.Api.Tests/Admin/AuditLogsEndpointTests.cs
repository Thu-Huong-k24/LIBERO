using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Admin;

/// <summary>
/// BE-108: <c>GET /api/admin/audit-logs</c> trên PostgreSQL thật (CONTRACT_MAPPING #45, UC-15, FR-CFG-03, BR-32, BR-36, BR-45, D-16, D-19).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AuditLogsEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Route = "/api/admin/audit-logs";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 2, 0, 0, TimeSpan.Zero);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private User _admin = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _admin = await AddUserAsync(UserRole.Admin, "Quản Trị Viên");
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- 401 / 403 ----------

    [Fact]
    public async Task FR_CFG_03_BR_32_WithoutToken_Returns401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().Anonymous().GetAsync(Route)).StatusCode);

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task FR_CFG_03_BR_32_NonAdmin_Returns403(UserRole role)
    {
        var user = await AddUserAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await As(user).GetAsync(Route)).StatusCode);
    }

    [Fact]
    public async Task FR_CFG_03_LockedAdmin_Returns403_AccountLocked()
    {
        var locked = await AddUserAsync(UserRole.Admin, status: UserStatus.Locked);

        var response = await As(locked).GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await response.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    // ---------- Happy path ----------

    [Fact]
    public async Task FR_CFG_03_BR_36_D_16_ReturnsNewestFirst_MapsActorTargetDetail_UtcTimes()
    {
        var reader = await AddUserAsync(UserRole.Reader, "Nguyễn Văn An");
        await AddLogsAsync(
            Log(AuditActions.AccountCreated, null, "User", "AD0001", "{}", T0),
            Log(AuditActions.ConfigChanged, _admin.UserId, "SystemConfig", "Business",
                "{\"before\": {\"maxBooks\": 5}, \"after\": {\"maxBooks\": 7}}", T0.AddMinutes(5)),
            Log(AuditActions.ProfileUpdated, reader.UserId, "User", reader.UserCode, "{\"note\": \"Đổi số điện thoại\"}", T0.AddMinutes(10)));

        var page = await GetAsync();

        Assert.Equal(3, page.TotalCount);
        Assert.Equal([AuditActions.ProfileUpdated, AuditActions.ConfigChanged, AuditActions.AccountCreated], page.Items.Select(i => i.Action));

        var config = page.Items[1];
        Assert.Equal(_admin.UserCode, config.UserCode);
        Assert.Equal("Quản Trị Viên", config.UserName);
        Assert.Equal("SystemConfig", config.TargetType);
        Assert.Equal("Business", config.TargetId);
        using (var detail = JsonDocument.Parse(config.Detail!))
            Assert.Equal(7, detail.RootElement.GetProperty("after").GetProperty("maxBooks").GetInt32());
        Assert.Equal(TimeSpan.Zero, config.CreatedAt.Offset);
        Assert.Equal(T0.AddMinutes(5), config.CreatedAt);

        var system = page.Items[2];
        Assert.Null(system.UserCode);
        Assert.Null(system.UserName);
        Assert.Null(system.Detail); // "{}" → null
    }

    [Fact]
    public async Task D_16_SameTimestamp_TieBreaksByNewestId()
    {
        await AddLogsAsync(
            Log(AuditActions.BookCreated, _admin.UserId, "Book", "1", "{}", T0),
            Log(AuditActions.BookUpdated, _admin.UserId, "Book", "1", "{}", T0));

        var page = await GetAsync();

        Assert.Equal([AuditActions.BookUpdated, AuditActions.BookCreated], page.Items.Select(i => i.Action));
        Assert.True(page.Items[0].AuditId > page.Items[1].AuditId);
    }

    [Fact]
    public async Task BR_45_Paging_PageSizeAndPageBeyondTotal()
    {
        await AddLogsAsync(Enumerable.Range(0, 5)
            .Select(i => Log(AuditActions.StockAdded, _admin.UserId, "Book", i.ToString(), "{}", T0.AddMinutes(i))).ToArray());

        var first = await GetAsync("?page=1&pageSize=2");
        var last = await GetAsync("?page=3&pageSize=2");
        var beyond = await GetAsync("?page=9&pageSize=2");

        Assert.Equal((1, 2, 5), (first.Page, first.PageSize, first.TotalCount));
        Assert.Equal(["4", "3"], first.Items.Select(i => i.TargetId));
        Assert.Equal(["0"], last.Items.Select(i => i.TargetId));
        Assert.Empty(beyond.Items);
        Assert.Equal(5, beyond.TotalCount);
    }

    [Theory]
    [InlineData("?page=0", "Page")]
    [InlineData("?pageSize=0", "PageSize")]
    [InlineData("?pageSize=101", "PageSize")]
    public async Task BR_45_InvalidPaging_Returns400_WithFieldErrors(string query, string field)
    {
        var response = await As(_admin).GetAsync(Route + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiError>(Web))!;
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains(error.FieldErrors!.Keys, k => k.EndsWith(field, StringComparison.Ordinal));
    }

    [Fact]
    public async Task NFR_05_Response_HasOnlyContractFields_NoIpOrUserAgent()
    {
        await AddLogsAsync(Log(AuditActions.PasswordChangeFailed, _admin.UserId, "User", _admin.UserCode, "{\"note\": \"Sai mật khẩu hiện tại\"}", T0,
            ip: IPAddress.Parse("203.0.113.7"), userAgent: "LIBERO-WPF/1.0"));

        var raw = await (await As(_admin).GetAsync(Route)).Content.ReadAsStringAsync();

        Assert.DoesNotContain("203.0.113.7", raw);
        Assert.DoesNotContain("LIBERO-WPF", raw);
        using var doc = JsonDocument.Parse(raw);
        var fields = doc.RootElement.GetProperty("items")[0].EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Equal(new HashSet<string> { "auditId", "userCode", "userName", "action", "targetType", "targetId", "detail", "createdAt" }, fields);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task BR_36_AuditLog_IsReadOnly_WriteMethodsReturn405(string method)
    {
        var response = await As(_admin).SendAsync(new HttpRequestMessage(new HttpMethod(method), Route));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task BR_36_RealAction_AppearsFirst_WithActorFromJwt()
    {
        var change = await As(_admin).PutAsJsonAsync("/api/admin/config", new UpdateSystemConfigRequest
        {
            Business = new UpdateBusinessParametersRequest { MaxBooks = 6, LoanDays = 14, FineRate = 5000m, ReserveHours = 72 }
        }, Web);
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        var newest = (await GetAsync()).Items[0];

        Assert.Equal(AuditActions.ConfigChanged, newest.Action);
        Assert.Equal(_admin.UserCode, newest.UserCode);
        Assert.Equal("SystemConfig", newest.TargetType);
        Assert.Contains("maxBooks", newest.Detail);
    }

    // ---------- Hỗ trợ ----------

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private async Task<PagedResult<AuditLogDto>> GetAsync(string query = "")
    {
        var response = await As(_admin).GetAsync(Route + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<AuditLogDto>>(Web))!;
    }

    private static AuditLog Log(string action, long? userId, string type, string id, string details, DateTimeOffset at,
        IPAddress? ip = null, string? userAgent = null) => new()
    {
        Action = action, UserId = userId, EntityType = type, EntityId = id, Details = details, CreatedAt = at,
        IpAddress = ip, UserAgent = userAgent
    };

    private async Task AddLogsAsync(params AuditLog[] logs)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        foreach (var log in logs)
        {
            db.AuditLogs.Add(log);
            await db.SaveChangesAsync(); // từng dòng để id tăng theo thứ tự thêm
        }
    }

    private async Task<User> AddUserAsync(UserRole role, string? fullName = null, UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        if (fullName is not null) user.FullName = fullName;
        user.Status = status;
        if (status == UserStatus.Locked)
        {
            user.LockReason = "Khóa để kiểm thử";
            user.LockedAt = DateTimeOffset.UtcNow;
        }

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
