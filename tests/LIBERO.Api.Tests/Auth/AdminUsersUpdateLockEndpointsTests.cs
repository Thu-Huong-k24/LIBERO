using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Auth;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LIBERO.Api.Tests.Auth;

/// <summary>
/// BE-105 phần 2: <c>PUT /api/admin/users/{id}</c> và <c>PUT /api/admin/users/{id}/lock</c> trên PostgreSQL thật
/// (CONTRACT_MAPPING #11, #12; UC-04; FR-USER-03/04; BR-26, BR-28, BR-29, BR-30, BR-32, BR-34, BR-36; D-13, D-14, D-27).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class AdminUsersUpdateLockEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private User _admin = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);
        _admin = await AddUserAsync(UserRole.Admin);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    // ================= 401 / 403 =================

    [Fact]
    public async Task BR_32_Update_WithoutToken_Returns401_AndChangesNothing()
    {
        var target = await AddUserAsync(fullName: "Tên Cũ");

        var response = await _factory.CreateClient().Anonymous().PutAsJsonAsync(Url(target), Update(target, fullName: "Tên Mới"), Web);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Tên Cũ", (await ReloadAsync(target)).FullName);
    }

    [Fact]
    public async Task BR_32_Lock_WithoutToken_Returns401_AndChangesNothing()
    {
        var target = await AddUserAsync();

        var response = await _factory.CreateClient().Anonymous().PutAsJsonAsync(LockUrl(target), Lock("x"), Web);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(UserStatus.Active, (await ReloadAsync(target)).Status);
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Librarian)]
    public async Task BR_32_Update_And_Lock_NonAdmin_Return403_AndChangeNothing(UserRole role)
    {
        var caller = await AddUserAsync(role);
        var target = await AddUserAsync(fullName: "Tên Cũ");

        var update = await As(caller).PutAsJsonAsync(Url(target), Update(target, fullName: "Tên Mới"), Web);
        var locked = await As(caller).PutAsJsonAsync(LockUrl(target), Lock("x"), Web);

        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        var reloaded = await ReloadAsync(target);
        Assert.Equal("Tên Cũ", reloaded.FullName);
        Assert.Equal(UserStatus.Active, reloaded.Status);
    }

    [Fact]
    public async Task BR_32_BR_29_Update_AdminWhoseAccountIsLocked_Returns403_AccountLocked()
    {
        var lockedAdmin = await AddUserAsync(UserRole.Admin, status: UserStatus.Locked);
        var target = await AddUserAsync();

        var response = await As(lockedAdmin).PutAsJsonAsync(Url(target), Update(target, fullName: "X"), Web);

        Assert.Equal(ApiErrorCodes.AccountLocked, (await AssertErrorAsync(response, HttpStatusCode.Forbidden)).Code);
    }

    // ================= #11 PUT /admin/users/{id} =================

    [Fact]
    public async Task FR_USER_03_Update_NameAndEmail_Returns200_NormalizesEmail_AndAuditsAccountUpdated()
    {
        var target = await AddUserAsync(fullName: "Tên Cũ");

        var response = await Admin().PutAsJsonAsync(Url(target),
            new UpdateUserRequest { FullName = "  Nguyễn Văn Mới  ", Email = "  Moi.Email@Test.LOCAL ", Role = target.Role }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!;
        Assert.Equal("Nguyễn Văn Mới", dto.FullName);
        Assert.Equal("moi.email@test.local", dto.Email); // BR-26: chữ thường, đã cắt khoảng trắng
        Assert.Equal(target.UserCode, dto.UserCode);
        Assert.Equal(UserRole.Reader, dto.Role);

        var row = await ReloadAsync(target);
        Assert.Equal("moi.email@test.local", row.Email);
        Assert.True(row.UpdatedAt > target.UpdatedAt);
        var logs = await AuditOfAsync(target.UserCode);
        var log = Assert.Single(logs, l => l.Action == AuditActions.AccountUpdated);
        Assert.Equal(_admin.UserId, log.UserId);
        Assert.DoesNotContain(logs, l => l.Action == AuditActions.RoleChanged);
    }

    [Fact]
    public async Task FR_USER_03_Update_NoRealChange_Returns200_AndWritesNoAudit()
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(Url(target), Update(target), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await AuditOfAsync(target.UserCode));
    }

    [Fact]
    public async Task BR_34_BR_36_Update_RoleChange_AuditsBeforeAfter_AndStaleTokenIsRejected()
    {
        var target = await AddUserAsync(UserRole.Librarian);
        var targetClient = As(target); // token phát lúc còn là Thủ thư
        Assert.Equal(HttpStatusCode.Forbidden, (await targetClient.GetAsync("/api/admin/users")).StatusCode);

        var response = await Admin().PutAsJsonAsync(Url(target), Update(target, role: UserRole.Admin), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(UserRole.Admin, (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!.Role);
        var log = Assert.Single(await AuditOfAsync(target.UserCode), l => l.Action == AuditActions.RoleChanged);
        Assert.Equal(_admin.UserId, log.UserId);
        using var details = JsonDocument.Parse(log.Details);
        Assert.Equal("Librarian", details.RootElement.GetProperty("before").GetProperty("role").GetString());
        Assert.Equal("Admin", details.RootElement.GetProperty("after").GetProperty("role").GetString());

        // BR-34: token cũ (role Librarian) không còn khớp users.role → 401, phải đăng nhập lại.
        Assert.Equal(HttpStatusCode.Unauthorized, (await targetClient.GetAsync("/api/admin/users")).StatusCode);
        // Token mới theo vai trò mới dùng được.
        Assert.Equal(HttpStatusCode.OK, (await As(await ReloadAsync(target)).GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task D_13_BR_34_Update_OwnRole_Returns400_FieldErrorsRole_AndKeepsAdmin()
    {
        var response = await Admin().PutAsJsonAsync(Url(_admin), Update(_admin, role: UserRole.Reader), Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(UpdateUserRequest.Role)));
        Assert.Equal(UserRole.Admin, (await ReloadAsync(_admin)).Role);
    }

    [Fact]
    public async Task D_13_Update_OwnNameAndEmail_WithSameRole_IsAllowed()
    {
        var response = await Admin().PutAsJsonAsync(Url(_admin), Update(_admin, fullName: "Quản trị viên mới"), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Quản trị viên mới", (await ReloadAsync(_admin)).FullName);
    }

    public enum Activity { OpenLoan, OverdueLoan, PendingReservation, ConfirmedReservation, UnpaidFine }

    [Theory]
    [InlineData(Activity.OpenLoan)]
    [InlineData(Activity.OverdueLoan)]
    [InlineData(Activity.PendingReservation)]
    [InlineData(Activity.ConfirmedReservation)]
    [InlineData(Activity.UnpaidFine)]
    public async Task D_14_Update_ReaderWithOpenActivity_CannotChangeRole_Returns400(Activity activity)
    {
        var reader = await AddUserAsync();
        await SeedActivityAsync(reader, activity);

        var response = await Admin().PutAsJsonAsync(Url(reader), Update(reader, role: UserRole.Librarian), Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(UpdateUserRequest.Role)));
        Assert.Equal(UserRole.Reader, (await ReloadAsync(reader)).Role);
        Assert.Empty(await AuditOfAsync(reader.UserCode));
    }

    [Fact]
    public async Task D_14_Update_ReaderWithOnlyClosedHistory_CanChangeRole()
    {
        var reader = await AddUserAsync();
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            var loan = Seed.NewLoan(reader.UserId, copies[0].BookCopyId, DateTimeOffset.UtcNow.AddDays(-20));
            loan.Status = LoanStatus.Returned;
            loan.ReturnDate = DateTimeOffset.UtcNow.AddDays(-10);
            loan.ReturnCondition = ReturnCondition.Good;
            db.Loans.Add(loan);
            await db.SaveChangesAsync();
            db.Fines.Add(new Fine
            {
                LoanId = loan.LoanId, FineType = FineType.Overdue, OverdueDays = 1, Amount = 5000m, Reason = "Đã thu",
                Status = FineStatus.Paid, AssessedAt = DateTimeOffset.UtcNow.AddDays(-10), PaidAt = DateTimeOffset.UtcNow.AddDays(-10),
                CollectedBy = _admin.UserId, PaymentMethod = "Cash"
            });
            await db.SaveChangesAsync();
        }

        var response = await Admin().PutAsJsonAsync(Url(reader), Update(reader, role: UserRole.Librarian), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(UserRole.Librarian, (await ReloadAsync(reader)).Role);
    }

    [Fact]
    public async Task D_14_Update_ReaderWithOpenActivity_CanStillEditNameAndEmail()
    {
        var reader = await AddUserAsync(fullName: "Tên Cũ");
        await SeedActivityAsync(reader, Activity.OpenLoan);

        var response = await Admin().PutAsJsonAsync(Url(reader), Update(reader, fullName: "Tên Mới"), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Tên Mới", (await ReloadAsync(reader)).FullName);
    }

    [Fact]
    public async Task BR_26_Update_DuplicateEmail_Returns409_AndChangesNothing()
    {
        var other = await AddUserAsync(email: "da.co@test.local");
        var target = await AddUserAsync(fullName: "Tên Cũ");

        var response = await Admin().PutAsJsonAsync(Url(target), Update(target, fullName: "Tên Mới", email: "DA.CO@test.local"), Web);

        Assert.Equal(ApiErrorCodes.DuplicateEmail, (await AssertErrorAsync(response, HttpStatusCode.Conflict)).Code);
        Assert.Equal("Tên Cũ", (await ReloadAsync(target)).FullName);
        Assert.NotEqual(other.UserId, target.UserId);
    }

    [Fact]
    public async Task BR_26_Update_KeepingOwnEmailInDifferentCase_IsNotADuplicate()
    {
        var target = await AddUserAsync(email: "chu.so.huu@test.local");

        var response = await Admin().PutAsJsonAsync(Url(target), Update(target, email: "Chu.So.Huu@TEST.local", fullName: "Tên Mới"), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("", "a@test.local", nameof(UpdateUserRequest.FullName))]
    [InlineData("   ", "a@test.local", nameof(UpdateUserRequest.FullName))]
    [InlineData("Tên", "khong-phai-email", nameof(UpdateUserRequest.Email))]
    [InlineData("Tên", "", nameof(UpdateUserRequest.Email))]
    public async Task BR_26_Update_InvalidInput_Returns400_WithFieldErrors(string name, string email, string field)
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(Url(target),
            new UpdateUserRequest { FullName = name, Email = email, Role = target.Role }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.True(error.FieldErrors!.ContainsKey(field));
    }

    [Fact]
    public async Task FR_USER_03_Update_InvalidRoleValue_Returns400()
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(Url(target),
            new UpdateUserRequest { FullName = "Tên", Email = target.Email, Role = (UserRole)99 }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(UpdateUserRequest.Role)));
    }

    [Theory]
    [InlineData(999999)]
    [InlineData(0)]
    public async Task FR_USER_03_Update_And_Lock_UnknownUser_Return404(int id)
    {
        var update = await Admin().PutAsJsonAsync($"/api/admin/users/{id}", Update(_admin), Web);
        var locked = await Admin().PutAsJsonAsync($"/api/admin/users/{id}/lock", Lock("x"), Web);

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, locked.StatusCode);
    }

    [Fact]
    public async Task BR_26_Update_ResponseNeverContainsSecrets()
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(Url(target), Update(target, fullName: "Tên Mới"), Web);
        var text = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("failedLoginCount", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(target.PasswordHash, text);
    }

    // ================= #12 PUT /admin/users/{id}/lock =================

    [Fact]
    public async Task BR_30_BR_36_Lock_WithReason_Returns200_StoresReasonAndTime_AndAudits()
    {
        var target = await AddUserAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var response = await Admin().PutAsJsonAsync(LockUrl(target), Lock("  Vi phạm nội quy  "), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!;
        Assert.Equal(UserStatus.Locked, dto.Status);
        Assert.Equal("Vi phạm nội quy", dto.LockReason);
        Assert.InRange(dto.LockedAt!.Value, before, DateTimeOffset.UtcNow.AddSeconds(5));

        var row = await ReloadAsync(target);
        Assert.Equal(UserStatus.Locked, row.Status);
        var log = Assert.Single(await AuditOfAsync(target.UserCode), l => l.Action == AuditActions.AccountLocked);
        Assert.Equal(_admin.UserId, log.UserId);
        Assert.Contains("Vi phạm nội quy", log.Details);
    }

    [Fact]
    public async Task BR_29_D_27_Lock_TakesEffectImmediately_ExistingTokenAndLoginAreRejected()
    {
        var target = await AddUserAsync();
        var targetClient = As(target);
        Assert.Equal(HttpStatusCode.OK, (await targetClient.GetAsync("/api/me")).StatusCode);

        await Admin().PutAsJsonAsync(LockUrl(target), Lock("Khóa kiểm thử"), Web);

        var me = await targetClient.GetAsync("/api/me");
        Assert.Equal(ApiErrorCodes.AccountLocked, (await AssertErrorAsync(me, HttpStatusCode.Forbidden)).Code);
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = target.Email, Password = "Pa55word!" }, Web);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await AssertErrorAsync(login, HttpStatusCode.Forbidden)).Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BR_30_Lock_WithoutReason_Returns400_FieldErrorsReason_AndStaysActive(string? reason)
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(LockUrl(target), new SetUserLockRequest { IsLocked = true, Reason = reason }, Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(SetUserLockRequest.Reason)));
        Assert.Equal(UserStatus.Active, (await ReloadAsync(target)).Status);
    }

    [Fact]
    public async Task BR_30_Lock_ReasonLengthBoundary_255Ok_256Rejected()
    {
        var ok = await AddUserAsync();
        var tooLong = await AddUserAsync();

        var okResponse = await Admin().PutAsJsonAsync(LockUrl(ok), Lock(new string('a', 255)), Web);
        var longResponse = await Admin().PutAsJsonAsync(LockUrl(tooLong), Lock(new string('a', 256)), Web);

        Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);
        var error = await AssertErrorAsync(longResponse, HttpStatusCode.BadRequest);
        Assert.True(error.FieldErrors!.ContainsKey(nameof(SetUserLockRequest.Reason)));
        Assert.Equal(UserStatus.Active, (await ReloadAsync(tooLong)).Status);
    }

    [Fact]
    public async Task BR_30_Lock_Self_Returns409_CannotLockSelf_AndStaysActive()
    {
        var response = await Admin().PutAsJsonAsync(LockUrl(_admin), Lock("Tự khóa"), Web);

        var error = await AssertErrorAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.CannotLockSelf, error.Code);
        Assert.Equal(UserStatus.Active, (await ReloadAsync(_admin)).Status);
        Assert.Empty(await AuditOfAsync(_admin.UserCode));
    }

    [Fact]
    public async Task BR_30_Lock_AnotherAdmin_IsAllowed()
    {
        var otherAdmin = await AddUserAsync(UserRole.Admin);

        var response = await Admin().PutAsJsonAsync(LockUrl(otherAdmin), Lock("Nghỉ việc"), Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task BR_28_BR_36_Unlock_RestoresActive_ClearsReasonAndFailedLoginCount_AndAudits()
    {
        var target = await AddUserAsync();
        await using (var db = NewDb())
        {
            var row = await db.Users.SingleAsync(u => u.UserId == target.UserId);
            row.Status = UserStatus.Locked;
            row.LockReason = "Sai mật khẩu 5 lần";
            row.LockedAt = DateTimeOffset.UtcNow;
            row.FailedLoginCount = 5;
            await db.SaveChangesAsync();
        }

        var response = await Admin().PutAsJsonAsync(LockUrl(target), new SetUserLockRequest { IsLocked = false }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<AdminUserDto>(Web))!;
        Assert.Equal(UserStatus.Active, dto.Status);
        Assert.Null(dto.LockReason);
        Assert.Null(dto.LockedAt);
        var after = await ReloadAsync(target);
        Assert.Equal(0, after.FailedLoginCount);
        Assert.Single(await AuditOfAsync(target.UserCode), l => l.Action == AuditActions.AccountUnlocked && l.UserId == _admin.UserId);

        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Identifier = target.Email, Password = "Pa55word!" }, Web);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task BR_30_Lock_AlreadyLocked_IsNoOp_KeepsOriginalReason_AndWritesNoSecondAudit()
    {
        var target = await AddUserAsync();
        await Admin().PutAsJsonAsync(LockUrl(target), Lock("Lý do ban đầu"), Web);

        var again = await Admin().PutAsJsonAsync(LockUrl(target), Lock("Lý do khác"), Web);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("Lý do ban đầu", (await again.Content.ReadFromJsonAsync<AdminUserDto>(Web))!.LockReason);
        Assert.Single(await AuditOfAsync(target.UserCode), l => l.Action == AuditActions.AccountLocked);
    }

    [Fact]
    public async Task BR_30_Unlock_AlreadyActive_IsNoOp_AndWritesNoAudit()
    {
        var target = await AddUserAsync();

        var response = await Admin().PutAsJsonAsync(LockUrl(target), new SetUserLockRequest { IsLocked = false }, Web);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await AuditOfAsync(target.UserCode));
    }

    // ================= Đồng thời =================

    [Fact]
    public async Task BR_30_Concurrent_TwoAdminsLockSameUser_BothOk_OneAuditRow_ReasonIsOfTheFirst()
    {
        var admin2 = await AddUserAsync(UserRole.Admin);
        var target = await AddUserAsync();

        var responses = await Concurrent.SendTogetherAsync(
            () => Admin().PutAsJsonAsync(LockUrl(target), Lock("Lý do A"), Web),
            () => As(admin2).PutAsJsonAsync(LockUrl(target), Lock("Lý do B"), Web));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var row = await ReloadAsync(target);
        Assert.Equal(UserStatus.Locked, row.Status);
        Assert.Contains(row.LockReason, new[] { "Lý do A", "Lý do B" });
        Assert.Single(await AuditOfAsync(target.UserCode), l => l.Action == AuditActions.AccountLocked);
    }

    [Fact]
    public async Task BR_26_Concurrent_TwoUpdatesToSameEmail_OneOk_OneDuplicateEmail409()
    {
        var a = await AddUserAsync();
        var b = await AddUserAsync();
        const string email = "tranh.chap@test.local";

        var responses = await Concurrent.SendTogetherAsync(
            () => Admin().PutAsJsonAsync(Url(a), Update(a, email: email), Web),
            () => Admin().PutAsJsonAsync(Url(b), Update(b, email: email), Web));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.DuplicateEmail, (await loser.Content.ReadFromJsonAsync<ApiError>(Web))!.Code);
    }

    [Fact]
    public async Task D_14_Concurrent_RoleChangeVersusBorrow_NeverLeavesALibrarianWithAnOpenLoan()
    {
        var reader = await AddUserAsync();
        var librarian = await AddUserAsync(UserRole.Librarian);
        int copyId;
        await using (var db = NewDb())
        {
            var (_, copies) = await Seed.AddBookWithCopiesAsync(db, 1);
            copyId = (int)copies[0].BookCopyId;
        }

        var responses = await Concurrent.SendTogetherAsync(
            () => Admin().PutAsJsonAsync(Url(reader), Update(reader, role: UserRole.Librarian), Web),
            () => As(librarian).PostAsJsonAsync("/api/loans",
                new CreateLoansRequest { UserCode = reader.UserCode, BookCopyIds = [copyId] }, Web));

        var role = (await ReloadAsync(reader)).Role;
        await using var check = NewDb();
        var hasLoan = await check.Loans.AnyAsync(l => l.UserId == reader.UserId);

        // Đúng hai kết cục hợp lệ, mỗi kết cục kiểm cả hai mã HTTP (một lỗi 500 ở bất kỳ request nào đều làm test fail):
        if (responses[0].StatusCode == HttpStatusCode.OK)
        {
            // Đổi vai trò trước: phiếu bị từ chối vì người này không còn là Độc giả (404), không có phiếu nào.
            Assert.Equal(HttpStatusCode.NotFound, responses[1].StatusCode);
            Assert.Equal(UserRole.Librarian, role);
            Assert.False(hasLoan);
        }
        else
        {
            // Lập phiếu trước: đổi vai trò bị chặn bởi D-14 (400), phiếu đã lập (201), vẫn là Độc giả.
            Assert.Equal(HttpStatusCode.BadRequest, responses[0].StatusCode);
            Assert.Equal(HttpStatusCode.Created, responses[1].StatusCode);
            Assert.Equal(UserRole.Reader, role);
            Assert.True(hasLoan);
        }
    }

    // ================= Hỗ trợ =================

    private LIBERO.Api.Data.LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient Admin() => As(_admin);

    private HttpClient As(User user) => _factory.CreateClient().AsRole(user.Role, (int)user.UserId);

    private static string Url(User user) => $"/api/admin/users/{user.UserId}";

    private static string LockUrl(User user) => $"/api/admin/users/{user.UserId}/lock";

    private static UpdateUserRequest Update(User user, string? fullName = null, string? email = null, UserRole? role = null) => new()
    {
        FullName = fullName ?? user.FullName,
        Email = email ?? user.Email,
        Role = role ?? user.Role
    };

    private static SetUserLockRequest Lock(string reason) => new() { IsLocked = true, Reason = reason };

    private async Task<User> AddUserAsync(
        UserRole role = UserRole.Reader, string? fullName = null, string? email = null, UserStatus status = UserStatus.Active)
    {
        await using var db = NewDb();
        var user = Seed.NewUser(role);
        if (fullName is not null) user.FullName = fullName;
        if (email is not null) user.Email = email;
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

    private async Task<User> ReloadAsync(User user)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().SingleAsync(u => u.UserId == user.UserId);
    }

    private async Task<List<AuditLog>> AuditOfAsync(string userCode)
    {
        await using var db = NewDb();
        return await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == "User" && a.EntityId == userCode).ToListAsync();
    }

    private async Task SeedActivityAsync(User reader, Activity activity)
    {
        await using var db = NewDb();
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, 2);
        var copy = copies[0];
        var now = DateTimeOffset.UtcNow;

        switch (activity)
        {
            case Activity.OpenLoan:
            case Activity.OverdueLoan:
                var loan = Seed.NewLoan(reader.UserId, copy.BookCopyId, now.AddDays(activity == Activity.OverdueLoan ? -30 : -1));
                loan.DueDate = activity == Activity.OverdueLoan ? now.AddDays(-16) : now.AddDays(13);
                loan.Status = activity == Activity.OverdueLoan ? LoanStatus.Overdue : LoanStatus.Borrowed;
                db.Loans.Add(loan);
                break;
            case Activity.PendingReservation:
            case Activity.ConfirmedReservation:
                var reservation = Seed.NewReservation(reader.UserId, book.BookId, copy.BookCopyId);
                reservation.Status = activity == Activity.ConfirmedReservation ? ReservationStatus.Confirmed : ReservationStatus.Pending;
                if (activity == Activity.ConfirmedReservation)
                {
                    reservation.ConfirmedBy = _admin.UserId;
                    reservation.ConfirmedAt = now;
                }
                db.Reservations.Add(reservation);
                break;
            case Activity.UnpaidFine:
                var returned = Seed.NewLoan(reader.UserId, copy.BookCopyId, now.AddDays(-30));
                returned.Status = LoanStatus.Returned;
                returned.ReturnDate = now.AddDays(-10);
                returned.ReturnCondition = ReturnCondition.Good;
                db.Loans.Add(returned);
                await db.SaveChangesAsync();
                db.Fines.Add(new Fine
                {
                    LoanId = returned.LoanId, FineType = FineType.Overdue, OverdueDays = 3, Amount = 15000m, Reason = "Chưa thu",
                    Status = FineStatus.Unpaid, AssessedAt = now.AddDays(-10)
                });
                break;
        }

        await db.SaveChangesAsync();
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
