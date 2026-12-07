using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Users;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-302 (phần DB, #32): kiểm thử tích hợp trên PostgreSQL thật cho <c>GET /api/readers/{code}/eligibility</c>
/// (FR-DESK-01, BR-01, BR-05, BR-07, BR-12, BR-17, BR-29, BR-32, BR-34, BR-35, BR-41…45, D-04, D-05, D-19, D-27, AC-03).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class ReaderEligibilityEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _librarianId;
    private int _lockedLibrarianId;
    private int _adminId;
    private int _readerId;
    private string _readerCode = null!;
    private string _readerName = null!;
    private string _librarianCode = null!;
    private string _adminCode = null!;
    private long _bookId;
    private List<long> _copyIds = [];

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = PostgresFixture.NewContext(_connectionString);

        var librarian = Seed.NewUser(UserRole.Librarian);
        var lockedLibrarian = Seed.NewUser(UserRole.Librarian);
        lockedLibrarian.Status = UserStatus.Locked;
        lockedLibrarian.LockReason = "Khóa kiểm thử";
        lockedLibrarian.LockedAt = DateTimeOffset.UtcNow;

        var admin = Seed.NewUser(UserRole.Admin);

        var reader = Seed.NewUser(UserRole.Reader);
        reader.UserCode = "RD" + reader.UserCode[1..].ToUpperInvariant();
        reader.FullName = "Nguyễn Văn Độc Giả";

        db.Users.AddRange(librarian, lockedLibrarian, admin, reader);
        await db.SaveChangesAsync();

        _librarianId = IdConversion.ToContract(librarian.UserId);
        _lockedLibrarianId = IdConversion.ToContract(lockedLibrarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
        _readerId = IdConversion.ToContract(reader.UserId);
        _readerCode = reader.UserCode;
        _readerName = reader.FullName;
        _librarianCode = librarian.UserCode;
        _adminCode = admin.UserCode;

        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 8);
        _bookId = book.BookId;
        _copyIds = copies.Select(c => c.BookCopyId).ToList();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private static string Url(string code) => $"/api/readers/{Uri.EscapeDataString(code)}/eligibility";

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
    {
        var error = await response.Content.ReadFromJsonAsync<ApiError>(Web);
        Assert.NotNull(error);
        return error;
    }

    private async Task<Loan> InsertLoanAsync(
        int copyIndex,
        DateTimeOffset borrowDate,
        DateTimeOffset dueDate,
        LoanStatus status = LoanStatus.Borrowed,
        DateTimeOffset? returnDate = null,
        ReturnCondition? returnCondition = null)
    {
        await using var db = NewDb();
        var loan = new Loan
        {
            UserId = _readerId,
            BookCopyId = _copyIds[copyIndex],
            BorrowDate = borrowDate,
            DueDate = dueDate,
            Status = status,
            ReturnDate = returnDate,
            ReturnCondition = returnCondition
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return loan;
    }

    private async Task InsertFineAsync(long loanId, decimal amount, FineStatus status, FineType type = FineType.Overdue)
    {
        await using var db = NewDb();
        db.Fines.Add(new Fine
        {
            LoanId = loanId,
            FineType = type,
            OverdueDays = type == FineType.Overdue ? 2 : 0,
            Amount = amount,
            Reason = "Kiểm thử phạt",
            Status = status,
            AssessedAt = DateTimeOffset.UtcNow.AddDays(-1),
            PaidAt = status == FineStatus.Paid ? DateTimeOffset.UtcNow : null,
            CollectedBy = status == FineStatus.Paid ? _librarianId : null,
            PaymentMethod = status == FineStatus.Paid ? "Cash" : null
        });
        await db.SaveChangesAsync();
    }

    // ================= 401 / 403 / D-27 / BR-34 =================

    [Fact]
    public async Task BE_302_BR_41_WithoutToken_Returns401ApiError()
    {
        var response = await _factory.CreateClient().GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(401, error.Status);
    }

    [Theory]
    [InlineData(UserRole.Reader)]
    [InlineData(UserRole.Admin)]
    public async Task BE_302_BR_32_NonLibrarianRole_Returns403Forbidden(UserRole role)
    {
        var userId = role == UserRole.Reader ? _readerId : _adminId;
        var response = await _factory.CreateClient().AsRole(role, userId).GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task BE_302_BR_29_D_27_LockedLibrarian_Returns403AccountLocked()
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _lockedLibrarianId)
            .GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(403, error.Status);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BE_302_BR_34_D_27_RoleChangedInDb_StaleLibrarianToken_Returns401()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        await using (var db = NewDb())
        {
            var lib = await db.Users.SingleAsync(u => u.UserId == _librarianId);
            lib.Role = UserRole.Reader;
            await db.SaveChangesAsync();
        }

        var response = await client.GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ================= 400 / 404 =================

    [Theory]
    [InlineData("   ")]
    [InlineData("123456789012345678901")] // 21 ký tự (> 20)
    public async Task BE_302_BR_45_InvalidUserCode_Returns400WithFieldErrors(string invalidCode)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(invalidCode));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey("Code"));
    }

    [Theory]
    [InlineData("NO-SUCH-CODE")]
    [InlineData("%")]
    [InlineData("RD%")]
    [InlineData("RD_")]
    public async Task BE_302_BR_43_UnknownOrWildcardCode_Returns404(string unknownCode)
    {
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(unknownCode));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(404, error.Status);
    }

    [Fact]
    public async Task BE_302_BR_43_NonReaderAccountCode_Returns404()
    {
        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        var libResp = await client.GetAsync(Url(_librarianCode));
        var adminResp = await client.GetAsync(Url(_adminCode));

        Assert.Equal(HttpStatusCode.NotFound, libResp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, adminResp.StatusCode);
    }

    // ================= Happy path & BR-01 / BR-12 / BR-35 =================

    [Fact]
    public async Task BE_302_FR_DESK_01_BR_01_BR_12_EligibleReader_IgnoresReturnedLoansAndPaidFines_CaseInsensitiveCode()
    {
        var now = DateTimeOffset.UtcNow;
        await InsertLoanAsync(0, now.AddDays(-2), now.AddDays(12));
        await InsertLoanAsync(1, now.AddDays(-1), now.AddDays(13));
        var returned = await InsertLoanAsync(
            2,
            now.AddDays(-20),
            now.AddDays(-6),
            LoanStatus.Returned,
            returnDate: now.AddDays(-7),
            returnCondition: ReturnCondition.Good);
        await InsertFineAsync(returned.LoanId, 20_000m, FineStatus.Paid);

        // Truyền mã chữ thường để kiểm tra so khớp không phân biệt hoa/thường.
        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(_readerCode.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<ReaderEligibilityDto>(Web);
        Assert.NotNull(dto);
        Assert.Equal(_readerCode, dto.UserCode);
        Assert.Equal(_readerName, dto.FullName);
        Assert.Equal(2, dto.ActiveLoanCount);
        Assert.Equal(5, dto.MaxLoans);
        Assert.Equal(0m, dto.UnpaidFineAmount);
    }

    [Fact]
    public async Task BE_302_FR_DESK_01_BR_01_BoundaryFourActiveLoans_IsEligible()
    {
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 4; i++)
            await InsertLoanAsync(i, now.AddDays(-1), now.AddDays(13));

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<ReaderEligibilityDto>(Web);
        Assert.NotNull(dto);
        Assert.Equal(4, dto.ActiveLoanCount);
        Assert.Equal(5, dto.MaxLoans);
    }

    [Fact]
    public async Task BE_302_FR_DESK_01_BR_35_MaxBooksChangeInSystemConfigs_AppliesImmediately()
    {
        var now = DateTimeOffset.UtcNow;
        await InsertLoanAsync(0, now.AddDays(-1), now.AddDays(13));
        await InsertLoanAsync(1, now.AddDays(-1), now.AddDays(13));

        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Url(_readerCode))).StatusCode);

        await using (var db = NewDb())
        {
            db.SystemConfigs.Add(new SystemConfig
            {
                ConfigKey = "MaxBooks",
                ConfigValue = "2",
                Description = "Test limit",
                IsSecret = false
            });
            await db.SaveChangesAsync();
        }

        var blocked = await client.GetAsync(Url(_readerCode));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var error = await ReadErrorAsync(blocked);
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, error.Code);
    }

    // ================= Biên ngày lịch giờ Việt Nam (D-05, D-19, BR-17) =================

    [Fact]
    public async Task BE_302_BR_05_BR_17_D_05_D_19_LoanDueEarlierSameVietnamDay_IsStillEligible_NextVietnamDay_Returns409Overdue()
    {
        // Đồng hồ cố định: 2026-12-11 09:00 giờ Việt Nam (= 02:00 UTC).
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 11, 9, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        // Phiếu Borrowed đến hạn 00:30 cùng ngày 11/12 giờ VN (= 2026-12-10T17:30Z): chưa sang ngày lịch kế tiếp.
        var loan = await InsertLoanAsync(
            0,
            VnTime.At(2026, 11, 27, 9, 0),
            VnTime.At(2026, 12, 11, 0, 30),
            LoanStatus.Borrowed);

        var client = timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var okResp = await client.GetAsync(Url(_readerCode));
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        // Chuyển đồng hồ sang 00:01 ngày 12/12 giờ VN (= 2026-12-11T17:01Z) dù job chưa đổi Status sang Overdue → 409.
        clock.Now = VnTime.At(2026, 12, 12, 0, 1);
        var overdueResp = await client.GetAsync(Url(_readerCode));
        Assert.Equal(HttpStatusCode.Conflict, overdueResp.StatusCode);
        var error = await ReadErrorAsync(overdueResp);
        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, error.Code);
        Assert.True(loan.LoanId > 0);
    }

    // ================= 409 cho từng điều kiện & thứ tự D-04 =================

    [Fact]
    public async Task BE_302_BR_07_BR_29_D_04_LockedReader_Returns409AccountLocked()
    {
        await using (var db = NewDb())
        {
            var reader = await db.Users.SingleAsync(u => u.UserId == _readerId);
            reader.Status = UserStatus.Locked;
            reader.LockReason = "Khóa vi phạm";
            reader.LockedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.AccountLocked, error.Code);
    }

    [Fact]
    public async Task BE_302_BR_05_BR_07_AC_03_ReaderWithUnpaidFines_Returns409WithTotalAmount()
    {
        var now = DateTimeOffset.UtcNow;
        var l1 = await InsertLoanAsync(0, now.AddDays(-20), now.AddDays(-6), LoanStatus.Returned, now.AddDays(-5), ReturnCondition.Good);
        var l2 = await InsertLoanAsync(1, now.AddDays(-18), now.AddDays(-4), LoanStatus.Returned, now.AddDays(-3), ReturnCondition.Good);
        var l3 = await InsertLoanAsync(2, now.AddDays(-15), now.AddDays(-1), LoanStatus.Returned, now.AddDays(-1), ReturnCondition.Good);

        await InsertFineAsync(l1.LoanId, 10_000m, FineStatus.Unpaid);
        await InsertFineAsync(l2.LoanId, 25_000m, FineStatus.Unpaid, FineType.Damaged);
        await InsertFineAsync(l3.LoanId, 50_000m, FineStatus.Paid);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, error.Code);
        Assert.Contains("35.000", error.Message);
    }

    [Fact]
    public async Task BE_302_BR_07_BR_17_AC_03_ReaderWithOverdueLoan_Returns409Overdue()
    {
        var now = DateTimeOffset.UtcNow;
        await InsertLoanAsync(0, now.AddDays(-20), now.AddDays(-6), LoanStatus.Overdue);

        var response = await _factory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(Url(_readerCode));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await ReadErrorAsync(response);
        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, error.Code);
    }

    [Fact]
    public async Task BE_302_FR_DESK_01_D_04_PriorityOrder_Locked_Fines_Overdue_Limit()
    {
        var now = DateTimeOffset.UtcNow;
        // Tạo đồng thời: khóa + phạt Unpaid + quá hạn + 5 phiếu đang mở.
        await using (var db = NewDb())
        {
            var reader = await db.Users.SingleAsync(u => u.UserId == _readerId);
            reader.Status = UserStatus.Locked;
            reader.LockReason = "Khóa";
            reader.LockedAt = now;
            await db.SaveChangesAsync();
        }

        var overdueLoan = await InsertLoanAsync(0, now.AddDays(-20), now.AddDays(-5), LoanStatus.Overdue);
        for (var i = 1; i < 5; i++)
            await InsertLoanAsync(i, now.AddDays(-2), now.AddDays(12));

        var returned = await InsertLoanAsync(5, now.AddDays(-30), now.AddDays(-16), LoanStatus.Returned, now.AddDays(-15), ReturnCondition.Good);
        await InsertFineAsync(returned.LoanId, 15_000m, FineStatus.Unpaid);

        var client = _factory.CreateClient().AsRole(UserRole.Librarian, _librarianId);

        // 1. Locked đứng đầu.
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ReadErrorAsync(await client.GetAsync(Url(_readerCode)))).Code);

        // 2. Mở khóa → còn nợ phạt.
        await using (var db = NewDb())
        {
            var reader = await db.Users.SingleAsync(u => u.UserId == _readerId);
            reader.Status = UserStatus.Active;
            reader.LockReason = null;
            reader.LockedAt = null;
            await db.SaveChangesAsync();
        }
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await ReadErrorAsync(await client.GetAsync(Url(_readerCode)))).Code);

        // 3. Đã thu phạt → còn quá hạn.
        await using (var db = NewDb())
        {
            var fine = await db.Fines.SingleAsync(f => f.LoanId == returned.LoanId);
            fine.Status = FineStatus.Paid;
            fine.PaidAt = now;
            fine.PaymentMethod = "Cash";
            await db.SaveChangesAsync();
        }
        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, (await ReadErrorAsync(await client.GetAsync(Url(_readerCode)))).Code);

        // 4. Đổi phiếu quá hạn về Borrowed còn hạn (vẫn giữ 5 phiếu mở) → vượt hạn mức.
        await using (var db = NewDb())
        {
            var loan = await db.Loans.SingleAsync(l => l.LoanId == overdueLoan.LoanId);
            loan.Status = LoanStatus.Borrowed;
            loan.DueDate = now.AddDays(5);
            await db.SaveChangesAsync();
        }
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, (await ReadErrorAsync(await client.GetAsync(Url(_readerCode)))).Code);
    }
}

