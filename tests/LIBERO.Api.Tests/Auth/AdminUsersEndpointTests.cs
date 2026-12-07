using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Auth;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Notifications;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-105 phần 1: <c>GET /api/admin/users</c> và <c>POST /api/admin/users</c> trên PostgreSQL thật
/// (CONTRACT_MAPPING #9, #10, UC-04, FR-USER-01/02, BR-26, BR-27, BR-32, BR-33, BR-36).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AdminUsersEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private User _admin = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _admin = await AddUserAsync("AD0001", UserRole.Admin, "Quản trị viên", "admin@test.local");
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ---------- 401 / 403 ----------

    [Fact]
    public async Task BR_32_List_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().Anonymous().GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task BR_32_Create_WithoutToken_Returns401_AndCreatesNothing()
    {
        var response = await _factory.CreateClient().Anonymous().PostAsJsonAsync("/api/admin/users", NewCreate(), Web);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task BR_32_List_NonAdmin_Returns403(UserRole role)
    {
        var user = await AddUserAsync(role: role);

        var response = await As(user).GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task BR_32_Create_NonAdmin_Returns403_AndCreatesNothing(UserRole role)
    {
        var user = await AddUserAsync(role: role);
        var before = await CountUsersAsync();

        var response = await As(user).PostAsJsonAsync("/api/admin/users", NewCreate(), Web);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_32_List_AdminWhoseAccountIsLocked_Returns403_AccountLocked()
    {
        var locked = await AddUserAsync(role: UserRole.Admin, status: UserStatus.Locked);

        var response = await As(locked).GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await response.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    // ---------- GET: danh sách ----------

    [Fact]
    public async Task FR_USER_01_List_ReturnsPagedAdminUserDtos()
    {
        await AddUserAsync("NV0001", UserRole.Librarian, "Thủ Thư Một");
        await AddUserAsync("22000001", UserRole.Reader, "Độc Giả Một");

        var page = await ListAsync();

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(1, page.Page);
        Assert.Equal(8, page.PageSize);
        Assert.Equal(["AD0001", "NV0001", "22000001"], page.Items.Select(u => u.UserCode));
        var admin = page.Items[0];
        Assert.Equal((int)_admin.UserId, admin.UserId);
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Equal(UserStatus.Active, admin.Status);
        Assert.Equal(TimeSpan.Zero, admin.CreatedAt.Offset);
    }

    [Fact]
    public async Task FR_USER_01_List_NeverReturnsPasswordHashOrLoginCounters()
    {
        await AddUserAsync("22000001", status: UserStatus.Locked);

        var json = await (await AdminClient().GetAsync("/api/admin/users")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("$2", json);
        Assert.DoesNotContain("failedLogin", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BR_30_List_LockedUser_ShowsLockReasonAndLockedAt()
    {
        await AddUserAsync("22000001", status: UserStatus.Locked);

        var locked = (await ListAsync("status=Locked")).Items.Single();

        Assert.Equal(UserStatus.Locked, locked.Status);
        Assert.Equal("Khóa để kiểm thử", locked.LockReason);
        Assert.NotNull(locked.LockedAt);
    }

    [Fact]
    public async Task FR_USER_01_List_FilterByRole_ReturnsOnlyThatRole()
    {
        await AddUserAsync("NV0001", UserRole.Librarian);
        await AddUserAsync("22000001", UserRole.Reader);
        await AddUserAsync("22000002", UserRole.Reader);

        var readers = await ListAsync("role=Reader");

        Assert.Equal(2, readers.TotalCount);
        Assert.All(readers.Items, u => Assert.Equal(UserRole.Reader, u.Role));
    }

    [Fact]
    public async Task FR_USER_01_List_FilterByStatus_ReturnsOnlyThatStatus()
    {
        await AddUserAsync("22000001");
        await AddUserAsync("22000002", status: UserStatus.Locked);

        var active = await ListAsync("status=Active");
        var locked = await ListAsync("status=Locked");

        Assert.Equal(2, active.TotalCount); // Admin + 1 độc giả
        Assert.Equal(["22000002"], locked.Items.Select(u => u.UserCode));
    }

    [Fact]
    public async Task FR_USER_01_List_FilterCombinesRoleStatusAndQuery()
    {
        await AddUserAsync("22000001", fullName: "Trần Văn An");
        await AddUserAsync("22000002", fullName: "Trần Văn Bình", status: UserStatus.Locked);
        await AddUserAsync("NV0001", UserRole.Librarian, "Trần Văn Cường");

        var result = await ListAsync("role=Reader&status=Active&query=tran");

        Assert.Equal(["22000001"], result.Items.Select(u => u.UserCode));
    }

    [Theory]
    [InlineData("nguyen")] // bỏ dấu
    [InlineData("NGUYỄN")] // hoa và có dấu
    [InlineData("nguyễn văn")]
    [InlineData("van   an")] // thu gọn khoảng trắng
    public async Task FR_USER_01_List_SearchByName_IsCaseAndAccentInsensitive(string query)
    {
        await AddUserAsync("22000001", fullName: "Nguyễn Văn An");
        await AddUserAsync("22000002", fullName: "Lê Thị Hoa");

        var result = await ListAsync("query=" + Uri.EscapeDataString(query));

        Assert.Equal(["22000001"], result.Items.Select(u => u.UserCode));
    }

    [Fact]
    public async Task FR_USER_01_List_SearchByUserCode_AndEmail()
    {
        await AddUserAsync("22000001", email: "an.nguyen@school.edu");
        await AddUserAsync("22000002", email: "hoa.le@school.edu");

        var byCode = await ListAsync("query=22000002");
        var byEmail = await ListAsync("query=AN.NGUYEN%40school");
        var byLowerCode = await ListAsync("query=ad0001");

        Assert.Equal(["22000002"], byCode.Items.Select(u => u.UserCode));
        Assert.Equal(["22000001"], byEmail.Items.Select(u => u.UserCode));
        Assert.Equal(["AD0001"], byLowerCode.Items.Select(u => u.UserCode));
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    public async Task FR_USER_01_List_SearchTreatsLikeWildcardsAsLiteralText(string query)
    {
        await AddUserAsync("22000001", fullName: "Nguyễn Văn An");

        var result = await ListAsync("query=" + Uri.EscapeDataString(query));

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task FR_USER_01_List_PagingIsServerSide_PageSizeAndTotalCount()
    {
        for (var i = 1; i <= 12; i++)
            await AddUserAsync($"22{i:000000}", email: $"u{i}@test.local");

        var page1 = await ListAsync("pageSize=5&page=1");
        var page3 = await ListAsync("pageSize=5&page=3");
        var beyond = await ListAsync("pageSize=5&page=9");

        Assert.Equal(13, page1.TotalCount);
        Assert.Equal(5, page1.Items.Count);
        Assert.Equal(3, page3.Items.Count);
        Assert.Equal(5, page3.PageSize);
        Assert.Empty(beyond.Items);
        Assert.Equal(13, beyond.TotalCount);
        Assert.Empty(page1.Items.Select(u => u.UserId).Intersect(page3.Items.Select(u => u.UserId)));
    }

    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("role=Hacker")]
    [InlineData("status=Banned")]
    public async Task BR_45_List_InvalidQuery_Returns400(string query)
    {
        var response = await AdminClient().GetAsync("/api/admin/users?" + query);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
    }

    [Fact]
    public async Task BR_45_List_PageSizeOfExactly100_IsAccepted()
    {
        var response = await AdminClient().GetAsync("/api/admin/users?pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- POST: tạo tài khoản ----------

    [Theory]
    [InlineData(UserRole.Reader, @"^22\d{6}$")]
    [InlineData(UserRole.Librarian, @"^NV\d{4}$")]
    [InlineData(UserRole.Admin, @"^AD\d{4}$")]
    public async Task FR_USER_02_BR_33_Create_Returns201_WithCodePrefixedByRole(UserRole role, string codePattern)
    {
        var request = NewCreate(role: role);

        var response = await AdminClient().PostAsJsonAsync("/api/admin/users", request, Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!;
        Assert.Matches(codePattern, dto.UserCode);
        Assert.Equal(role, dto.Role);
        Assert.Equal(UserStatus.Active, dto.Status);
        Assert.Equal(request.FullName, dto.FullName);
        Assert.Equal(request.Email, dto.Email);
        Assert.Null(dto.IdentityNumber);
        Assert.Null(dto.LockReason);
        Assert.Null(dto.LockedAt);
        Assert.Equal(TimeSpan.Zero, dto.CreatedAt.Offset);
    }

    [Fact]
    public async Task BR_33_Create_CodeIsMaxExistingOfThatPrefixPlusOne()
    {
        await AddUserAsync("NV0007", UserRole.Librarian); // như tài khoản demo
        await AddUserAsync("22520003");

        var librarian = (await CreateAsync(NewCreate(role: UserRole.Librarian)))!;
        var reader = (await CreateAsync(NewCreate(role: UserRole.Reader)))!;
        var admin = (await CreateAsync(NewCreate(role: UserRole.Admin)))!;

        Assert.Equal("NV0008", librarian.UserCode);
        Assert.Equal("22520004", reader.UserCode);
        Assert.Equal("AD0002", admin.UserCode); // AD0001 là Admin của test
    }

    [Fact]
    public async Task BR_27_Create_TemporaryPassword_IsBcryptHashed_AndNeverReturned()
    {
        var request = NewCreate(password: "MatKhauTam#2026");

        var response = await AdminClient().PostAsJsonAsync("/api/admin/users", request, Web);
        var json = await response.Content.ReadAsStringAsync();
        var dto = JsonSerializer.Deserialize<AdminUserDto>(json, Web)!;

        Assert.DoesNotContain("MatKhauTam", json);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        var stored = await FindByCodeAsync(dto.UserCode);
        Assert.StartsWith("$2", stored.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("MatKhauTam#2026", stored.PasswordHash));
    }

    [Fact]
    public async Task BR_33_Create_NewAccount_CanLoginWithTheTemporaryPassword()
    {
        var request = NewCreate(role: UserRole.Librarian, password: "MatKhauTam#2026");
        await CreateAsync(request);

        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LIBERO.Contracts.Auth.LoginRequest { Identifier = request.Email, Password = "MatKhauTam#2026" }, Web);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(UserRole.Librarian, (await login.Content.ReadFromJsonAsync<LIBERO.Contracts.Auth.LoginResponse>(Web))!.Role);
    }

    [Fact]
    public async Task BR_26_Create_EmailStoredLowerCase_AndTrimmed()
    {
        var dto = (await CreateAsync(NewCreate(email: "  Thu.Thu@Test.LOCAL ", fullName: "  Thủ Thư Mới ")))!;

        Assert.Equal("thu.thu@test.local", dto.Email);
        Assert.Equal("Thủ Thư Mới", dto.FullName);
    }

    [Fact]
    public async Task BR_26_Create_DuplicateEmail_Returns409_DuplicateEmail_CaseInsensitive()
    {
        await AddUserAsync("22000001", email: "da.co@test.local");
        var before = await CountUsersAsync();

        var response = await AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "DA.CO@test.local"), Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateEmail, error.Code);
        Assert.Equal(before, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_27_Create_TemporaryPasswordOf7Chars_Returns400_8CharsAccepted()
    {
        var tooShort = await AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(password: "1234567"), Web);
        var exact = await AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(password: "12345678"), Web);

        var error = await AssertErrorAsync(tooShort, HttpStatusCode.BadRequest);
        Assert.Contains(nameof(CreateUserRequest.TemporaryPassword), error.FieldErrors!.Keys);
        Assert.Equal(HttpStatusCode.Created, exact.StatusCode);
    }

    [Fact]
    public async Task BR_45_Create_InvalidEmailAndEmptyPassword_Return400_WithFieldErrors()
    {
        var json = """{"fullName":"Tên hợp lệ","email":"khong-phai-email","role":"Reader","temporaryPassword":""}""";

        var response = await AdminClient().PostAsync("/api/admin/users", new StringContent(json, Encoding.UTF8, "application/json"));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.Contains("Email", error.FieldErrors!.Keys);
        Assert.Contains("TemporaryPassword", error.FieldErrors.Keys);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_45_Create_UndefinedRole_Returns400_FieldErrorOnRole()
    {
        var json = $$"""{"fullName":"Tên hợp lệ","email":"{{Guid.NewGuid():N}}@test.local","role":99,"temporaryPassword":"MatKhauTam#1"}""";

        var response = await AdminClient().PostAsync("/api/admin/users", new StringContent(json, Encoding.UTF8, "application/json"));

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("Role", error.FieldErrors!.Keys);
        Assert.Equal(1, await CountUsersAsync());
    }

    [Fact]
    public async Task BR_45_Create_WhitespaceOnlyFullName_Returns400_FieldErrorOnFullName()
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(fullName: "   "), Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("FullName", error.FieldErrors!.Keys);
    }

    [Fact]
    public async Task BR_45_Create_EmptyBody_Returns400()
    {
        var response = await AdminClient().PostAsync("/api/admin/users", new StringContent("", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Audit (BR-36) ----------

    [Fact]
    public async Task BR_36_Create_WritesAccountCreatedAudit_ActorIsTheAdmin_WithoutPassword()
    {
        var dto = (await CreateAsync(NewCreate(role: UserRole.Librarian, password: "MatKhauBiMat#999")))!;

        await using var db = PostgresFixture.NewContext(_connectionString);
        var log = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == AuditActions.AccountCreated && a.EntityId == dto.UserCode);
        Assert.Equal(_admin.UserId, log.UserId);
        Assert.Contains("Librarian", log.Details);
        Assert.DoesNotContain("MatKhauBiMat", log.Details);
        Assert.DoesNotContain("$2", log.Details);
    }

    [Fact]
    public async Task BR_36_Create_Rejected_WritesNoAudit_AndUsesNoCode()
    {
        await AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "admin@test.local"), Web); // trùng email của Admin

        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(0, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.AccountCreated));
        var next = (await CreateAsync(NewCreate(role: UserRole.Admin)))!;
        Assert.Equal("AD0002", next.UserCode);
    }

    // ---------- Email kích hoạt (BR-33, D-29) ----------

    [Fact]
    public async Task BR_33_Create_WithSendActivationEmail_QueuesOneEmail_WithoutTemporaryPassword()
    {
        var client = OutboxClient();
        var request = NewCreate(sendActivation: true, password: "MatKhauTam#2026");

        var response = await client.PostAsJsonAsync("/api/admin/users", request, Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!;
        await using var db = PostgresFixture.NewContext(_connectionString);
        var mail = await db.EmailOutbox.AsNoTracking().SingleAsync();
        Assert.Equal(request.Email, mail.ToAddress);
        Assert.Equal(dto.UserId, (int)mail.UserId!.Value);
        Assert.Equal(EmailStatus.Pending, mail.Status);
        Assert.Contains(dto.UserCode, mail.Body);
        Assert.DoesNotContain("MatKhauTam", mail.Body);
    }

    [Fact]
    public async Task BR_33_Create_WithoutSendActivationEmail_QueuesNoEmail()
    {
        var response = await OutboxClient().PostAsJsonAsync("/api/admin/users", NewCreate(sendActivation: false), Web);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(0, await db.EmailOutbox.CountAsync());
    }

    [Fact]
    public async Task BR_33_Create_Rejected_QueuesNoEmail()
    {
        var response = await OutboxClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "admin@test.local", sendActivation: true), Web);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var db = PostgresFixture.NewContext(_connectionString);
        Assert.Equal(0, await db.EmailOutbox.CountAsync());
    }

    // ---------- Đồng thời (BR-33, BR-38) ----------

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task BR_33_Create_ManyAtOnce_SameRole_AllSucceed_WithDistinctCodes(UserRole role)
    {
        var results = await Concurrent.RunTogetherAsync(
            Enumerable.Range(0, 6).Select(_ => (Func<Task<HttpResponseMessage>>)(() =>
                AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(role: role), Web))).ToArray());

        Assert.All(results, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var codes = new List<string>();
        foreach (var r in results)
            codes.Add((await r.Content.ReadFromJsonAsync<AdminUserDto>(Web))!.UserCode);
        Assert.Equal(6, codes.Distinct().Count());
    }

    [Fact]
    public async Task BR_26_Create_SameEmailAtOnce_ExactlyOneSucceeds_OthersGet409()
    {
        var results = await Concurrent.RunTogetherAsync(
            () => AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "dongthoi@test.local"), Web),
            () => AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "dongthoi@test.local"), Web),
            () => AdminClient().PostAsJsonAsync("/api/admin/users", NewCreate(email: "dongthoi@test.local"), Web));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var losers = results.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
        Assert.Equal(2, losers.Count);
        foreach (var loser in losers)
            Assert.Equal(ApiErrorCodes.DuplicateEmail, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    // ---------- Hỗ trợ ----------

    private HttpClient AdminClient() => As(_admin);

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private HttpClient OutboxClient()
        => _factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
            services.AddScoped<IEmailSender, OutboxEmailSender>())).CreateClient().AsRole(UserRole.Admin, (int)_admin.UserId);

    private async Task<PagedResult<AdminUserDto>> ListAsync(string? query = null)
    {
        var response = await AdminClient().GetAsync("/api/admin/users" + (query is null ? "" : "?" + query));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<AdminUserDto>>(Web))!;
    }

    private async Task<AdminUserDto?> CreateAsync(CreateUserRequest request)
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/users", request, Web);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<AdminUserDto>(Web);
    }

    private static CreateUserRequest NewCreate(
        UserRole role = UserRole.Reader, string? email = null, string? fullName = null, string? password = null, bool sendActivation = false)
    {
        var token = Guid.NewGuid().ToString("N");
        return new CreateUserRequest
        {
            FullName = fullName ?? "Người dùng " + token[..6],
            Email = email ?? $"{token}@test.local",
            Role = role,
            TemporaryPassword = password ?? "MatKhauTam#1",
            SendActivationEmail = sendActivation
        };
    }

    private async Task<User> AddUserAsync(
        string? code = null, UserRole role = UserRole.Reader, string? fullName = null, string? email = null,
        UserStatus status = UserStatus.Active)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        var user = Seed.NewUser(role);
        if (code is not null)
            user.UserCode = code;
        if (fullName is not null)
            user.FullName = fullName;
        if (email is not null)
            user.Email = email;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pa55word!", workFactor: 4);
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

    private async Task<User> FindByCodeAsync(string code)
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.AsNoTracking().SingleAsync(u => u.UserCode == code);
    }

    private async Task<int> CountUsersAsync()
    {
        await using var db = PostgresFixture.NewContext(_connectionString);
        return await db.Users.CountAsync();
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
