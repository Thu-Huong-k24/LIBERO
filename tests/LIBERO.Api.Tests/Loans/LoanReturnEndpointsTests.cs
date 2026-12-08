using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Data;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Persistence;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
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
/// BE-303 (phần DB, #34–#35): <c>GET /api/loans/by-barcode/{barcode}</c> và <c>POST /api/loans/{id}/return</c>
/// trên PostgreSQL thật (FR-DESK-04…07, BR-05, BR-06, BR-09, BR-16…18, BR-21, BR-32, BR-35, BR-36, BR-38, BR-41…45, D-01, D-05, D-19, AC-04, AC-06, AC-08).
/// </summary>
[Collection(PostgresFixture.CollectionName)]
public class LoanReturnEndpointsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private string _connectionString = null!;
    private PostgresApiFactory _factory = null!;
    private int _librarianId;
    private int _librarian2Id;
    private int _lockedLibrarianId;
    private int _adminId;
    private int _readerId;
    private string _readerCode = null!;

    public async Task InitializeAsync()
    {
        _connectionString = await postgres.CreateMigratedDatabaseAsync();
        _factory = new PostgresApiFactory(_connectionString);

        await using var db = NewDb();
        var librarian = Seed.NewUser(UserRole.Librarian);
        var librarian2 = Seed.NewUser(UserRole.Librarian);
        var lockedLibrarian = Seed.NewUser(UserRole.Librarian);
        lockedLibrarian.Status = UserStatus.Locked;
        lockedLibrarian.LockReason = "Khóa kiểm thử";
        lockedLibrarian.LockedAt = DateTimeOffset.UtcNow;
        var admin = Seed.NewUser(UserRole.Admin);
        var reader = Seed.NewUser(UserRole.Reader);

        db.Users.AddRange(librarian, librarian2, lockedLibrarian, admin, reader);
        await db.SaveChangesAsync();

        _librarianId = IdConversion.ToContract(librarian.UserId);
        _librarian2Id = IdConversion.ToContract(librarian2.UserId);
        _lockedLibrarianId = IdConversion.ToContract(lockedLibrarian.UserId);
        _adminId = IdConversion.ToContract(admin.UserId);
        _readerId = IdConversion.ToContract(reader.UserId);
        _readerCode = reader.UserCode;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private LiberoDbContext NewDb() => PostgresFixture.NewContext(_connectionString);

    private HttpClient Librarian(int? id = null) => _factory.CreateClient().AsRole(UserRole.Librarian, id ?? _librarianId);

    private static string ByBarcodeUrl(string barcode) => $"/api/loans/by-barcode/{Uri.EscapeDataString(barcode)}";

    private static string ReturnUrl(long loanId) => $"/api/loans/{loanId}/return";

    private static Task<HttpResponseMessage> PostReturn(HttpClient client, long loanId, ReturnCondition condition, bool cashCollected)
        => client.PostAsJsonAsync(ReturnUrl(loanId), new ReturnLoanRequest { Condition = condition, CashCollected = cashCollected }, Web);

    private static async Task<ApiError> ErrorOf(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<ApiError>(Web) ?? throw new InvalidOperationException("Không đọc được ApiError.");

    private async Task<(Book Book, BookCopy Copy, Loan Loan)> SeedOpenLoanAsync(
        DateTimeOffset borrowDate,
        DateTimeOffset dueDate,
        LoanStatus status = LoanStatus.Borrowed,
        decimal price = 100_000m,
        bool isActiveBook = true)
    {
        await using var db = NewDb();
        var (book, copies) = await Seed.AddBookWithCopiesAsync(db, copies: 1);
        book.Price = price;
        book.IsActive = isActiveBook;
        book.AvailableCopies = 0;

        var copy = copies[0];
        copy.Status = CopyStatus.Borrowed;

        var loan = new Loan
        {
            UserId = _readerId,
            BookCopyId = copy.BookCopyId,
            LibrarianId = _librarianId,
            BorrowDate = borrowDate,
            DueDate = dueDate,
            Status = status
        };
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return (book, copy, loan);
    }

    // ================= 401 / 403 / 400 / 404 cho #34 và #35 =================

    [Fact]
    public async Task BE_303_BR_32_BR_41_D_27_ByBarcodeAndReturn_AuthAndRoleChecks()
    {
        var (_, copy, loan) = await SeedOpenLoanAsync(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(12));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(ByBarcodeUrl(copy.Barcode))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostReturn(_factory.CreateClient(), loan.LoanId, ReturnCondition.Good, false)).StatusCode);

        foreach (var (role, userId) in new[] { (UserRole.Reader, _readerId), (UserRole.Admin, _adminId) })
        {
            var client = _factory.CreateClient().AsRole(role, userId);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ByBarcodeUrl(copy.Barcode))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await PostReturn(client, loan.LoanId, ReturnCondition.Good, false)).StatusCode);
        }

        var lockedClient = _factory.CreateClient().AsRole(UserRole.Librarian, _lockedLibrarianId);
        var lockedPreview = await lockedClient.GetAsync(ByBarcodeUrl(copy.Barcode));
        Assert.Equal(HttpStatusCode.Forbidden, lockedPreview.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(lockedPreview)).Code);

        var lockedReturn = await PostReturn(lockedClient, loan.LoanId, ReturnCondition.Good, false);
        Assert.Equal(HttpStatusCode.Forbidden, lockedReturn.StatusCode);
        Assert.Equal(ApiErrorCodes.AccountLocked, (await ErrorOf(lockedReturn)).Code);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("LB-123456789012345678901234567890123456789012345678")] // 51 ký tự (> 50)
    public async Task BE_303_BR_45_ByBarcode_InvalidBarcode_Returns400WithFieldErrors(string invalidBarcode)
    {
        var response = await Librarian().GetAsync(ByBarcodeUrl(invalidBarcode));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await ErrorOf(response);
        Assert.Equal(ApiErrorCodes.ValidationFailed, error.Code);
        Assert.NotNull(error.FieldErrors);
        Assert.True(error.FieldErrors.ContainsKey("Barcode"));
    }

    [Theory]
    [InlineData("LB-KHONG-TON-TAI")]
    [InlineData("%")]
    [InlineData("LB-%")]
    [InlineData("LB_")]
    public async Task BE_303_BR_43_ByBarcode_UnknownOrWildcard_Returns404(string barcode)
    {
        await SeedOpenLoanAsync(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(13));

        var response = await Librarian().GetAsync(ByBarcodeUrl(barcode));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BE_303_BR_43_ByBarcode_ReturnedLoan_Returns404()
    {
        var now = DateTimeOffset.UtcNow;
        var (_, copy, loan) = await SeedOpenLoanAsync(now.AddDays(-10), now.AddDays(4));
        Assert.Equal(HttpStatusCode.OK, (await PostReturn(Librarian(), loan.LoanId, ReturnCondition.Good, false)).StatusCode);

        var response = await Librarian().GetAsync(ByBarcodeUrl(copy.Barcode));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BE_303_BR_43_BR_45_Return_InvalidConditionOrMissingLoan()
    {
        var (_, _, loan) = await SeedOpenLoanAsync(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(13));

        var invalidResp = await PostReturn(Librarian(), loan.LoanId, (ReturnCondition)99, false);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);
        var err = await ErrorOf(invalidResp);
        Assert.Equal(ApiErrorCodes.ValidationFailed, err.Code);
        Assert.NotNull(err.FieldErrors);
        Assert.True(err.FieldErrors.ContainsKey(nameof(ReturnLoanRequest.Condition)));

        Assert.Equal(HttpStatusCode.NotFound, (await PostReturn(Librarian(), 999_999, ReturnCondition.Good, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostReturn(Librarian(), 0, ReturnCondition.Good, false)).StatusCode);
    }

    // ================= #34 Xem trước trả sách =================

    [Fact]
    public async Task BE_303_FR_DESK_04_BR_06_ByBarcode_OnTime_CaseInsensitive_ReturnsPreviewWithZeroFineAndCompensation()
    {
        var now = DateTimeOffset.UtcNow;
        var (book, copy, loan) = await SeedOpenLoanAsync(now.AddDays(-3), now.AddDays(11), price: 85_000m);

        var response = await Librarian().GetAsync(ByBarcodeUrl(copy.Barcode.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = await response.Content.ReadFromJsonAsync<LoanReturnPreviewDto>(Web);
        Assert.NotNull(preview);
        Assert.Equal(IdConversion.ToContract(loan.LoanId), preview.Loan.LoanId);
        Assert.Equal(copy.Barcode, preview.Loan.Barcode);
        Assert.Equal(_readerCode, preview.Loan.ReaderUserCode);
        Assert.Equal(LoanStatus.Borrowed, preview.Loan.Status);
        Assert.Equal(0, preview.Loan.OverdueDays);
        Assert.Equal(0m, preview.Loan.FineAmount);
        Assert.Equal(85_000m, preview.BookPrice);
        Assert.Equal(105_000m, preview.CompensationAmount); // 85.000 + 20.000 (BR-06)
        Assert.Equal(book.Title, preview.Loan.BookTitle);
    }

    [Fact]
    public async Task BE_303_FR_DESK_04_BR_17_D_05_D_19_ByBarcode_VietnamCalendarBoundary_ReadOnlyDoesNotCreateFineOrMutateDb()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 11, 23, 50)); // 23:50 ngày 11/12 giờ VN
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        // DueDate 00:30 ngày 11/12 giờ VN → 23:50 cùng ngày vẫn đúng hạn (0 ngày trễ, AC-08).
        var (_, copy, loan) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 27, 9, 0),
            VnTime.At(2026, 12, 11, 0, 30),
            LoanStatus.Borrowed);

        var client = timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var sameDay = (await (await client.GetAsync(ByBarcodeUrl(copy.Barcode))).Content.ReadFromJsonAsync<LoanReturnPreviewDto>(Web))!;
        Assert.Equal(LoanStatus.Borrowed, sameDay.Loan.Status);
        Assert.Equal(0, sameDay.Loan.OverdueDays);
        Assert.Equal(0m, sameDay.Loan.FineAmount);

        // Sang 00:01 ngày 12/12 giờ VN: job chưa chạy nhưng tạm tính 1 ngày trễ = 5.000 ₫ (BR-17, AC-08).
        clock.Now = VnTime.At(2026, 12, 12, 0, 1);
        var nextDay = (await (await client.GetAsync(ByBarcodeUrl(copy.Barcode))).Content.ReadFromJsonAsync<LoanReturnPreviewDto>(Web))!;
        Assert.Equal(LoanStatus.Overdue, nextDay.Loan.Status);
        Assert.Equal(1, nextDay.Loan.OverdueDays);
        Assert.Equal(5_000m, nextDay.Loan.FineAmount);

        // Chỉ đọc: không tạo dòng fines và không tự đổi Status trong DB (BR-17).
        await using var db = NewDb();
        Assert.Empty(await db.Fines.Where(f => f.LoanId == loan.LoanId).ToListAsync());
        Assert.Equal(LoanStatus.Borrowed, (await db.Loans.SingleAsync(l => l.LoanId == loan.LoanId)).Status);
    }

    [Fact]
    public async Task BE_303_BR_21_BR_35_ByBarcode_InactiveBook_AndUpdatedFineRate_ApplyImmediately()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 9, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        await using (var db = NewDb())
        {
            db.SystemConfigs.Add(new SystemConfig
            {
                ConfigKey = "FineRate",
                ConfigValue = "8000",
                Description = "Test override",
                IsSecret = false
            });
            await db.SaveChangesAsync();
        }

        // Trễ 2 ngày lịch giờ VN trên đầu sách đã IsActive = false (BR-21).
        var (_, copy, _) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 26, 9, 0),
            VnTime.At(2026, 12, 10, 9, 0),
            LoanStatus.Borrowed,
            isActiveBook: false);

        var response = await timedFactory.CreateClient()
            .AsRole(UserRole.Librarian, _librarianId)
            .GetAsync(ByBarcodeUrl(copy.Barcode));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<LoanReturnPreviewDto>(Web))!;
        Assert.Equal(2, preview.Loan.OverdueDays);
        Assert.Equal(16_000m, preview.Loan.FineAmount);
    }

    // ================= #35 Xác nhận trả sách =================

    [Fact]
    public async Task BE_303_FR_DESK_05_BR_09_AC_08_ReturnGoodOnDueDate_NoFine_RestoresCopyAndStock()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 11, 22, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        var (book, copy, loan) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 27, 9, 0),
            VnTime.At(2026, 12, 11, 8, 0));

        var response = await PostReturn(
            timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId),
            loan.LoanId,
            ReturnCondition.Good,
            cashCollected: false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ReturnLoanResponse>(Web))!;
        Assert.Equal(LoanStatus.Returned, body.Loan.Status);
        Assert.Equal(ReturnCondition.Good, body.Loan.ReturnCondition);
        Assert.NotNull(body.Loan.ReturnDate);
        Assert.Equal(0, body.Loan.OverdueDays);
        Assert.Equal(0m, body.Loan.FineAmount);
        Assert.Empty(body.Fines);

        await using var db = NewDb();
        var updatedCopy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copy.BookCopyId);
        Assert.Equal(CopyStatus.Available, updatedCopy.Status);
        Assert.Equal(CopyCondition.Good, updatedCopy.ConditionStatus);
        var updatedBook = await db.Books.SingleAsync(b => b.BookId == book.BookId);
        Assert.Equal(1, updatedBook.AvailableCopies);
        Assert.Empty(await db.Fines.Where(f => f.LoanId == loan.LoanId).ToListAsync());
        Assert.Empty(await db.AuditLogs.Where(a => a.Action == AuditActions.FineCollected).ToListAsync());
    }

    [Fact]
    public async Task BE_303_FR_DESK_05_07_BR_05_BR_16_BR_36_AC_06_ReturnGoodOverdue_CashCollected_CreatesPaidFineAndAudit()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 9, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        // Trễ 3 ngày lịch VN → 3 × 5.000 = 15.000 ₫.
        var (_, _, loan) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 25, 9, 0),
            VnTime.At(2026, 12, 9, 18, 0),
            LoanStatus.Overdue);

        var response = await PostReturn(
            timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId),
            loan.LoanId,
            ReturnCondition.Good,
            cashCollected: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ReturnLoanResponse>(Web))!;
        Assert.Equal(LoanStatus.Returned, body.Loan.Status);
        Assert.Equal(3, body.Loan.OverdueDays);
        Assert.Equal(15_000m, body.Loan.FineAmount);

        var fineDto = Assert.Single(body.Fines);
        Assert.Equal(FineType.Overdue, fineDto.FineType);
        Assert.Equal(3, fineDto.OverdueDays);
        Assert.Equal(15_000m, fineDto.Amount);
        Assert.Equal(FineStatus.Paid, fineDto.Status);
        Assert.NotNull(fineDto.PaidAt);
        Assert.Equal(_readerCode, fineDto.ReaderUserCode);

        await using var db = NewDb();
        var fine = await db.Fines.SingleAsync(f => f.FineId == fineDto.FineId);
        Assert.Equal(_librarianId, fine.CollectedBy);
        Assert.Equal("Cash", fine.PaymentMethod);

        var audit = Assert.Single(await db.AuditLogs.Where(a => a.Action == AuditActions.FineCollected).ToListAsync());
        Assert.Equal("Fine", audit.EntityType);
        Assert.Equal(fineDto.FineId.ToString(CultureInfo.InvariantCulture), audit.EntityId);
        Assert.Equal(_librarianId, audit.UserId);
    }

    [Fact]
    public async Task BE_303_BR_05_BR_16_ReturnOverdue_Unpaid_BlocksNextBorrowEligibility()
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 9, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        var (_, _, loan) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 25, 9, 0),
            VnTime.At(2026, 12, 10, 9, 0));

        var client = timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId);
        var returnResp = await PostReturn(client, loan.LoanId, ReturnCondition.Good, cashCollected: false);
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);

        var body = (await returnResp.Content.ReadFromJsonAsync<ReturnLoanResponse>(Web))!;
        var fineDto = Assert.Single(body.Fines);
        Assert.Equal(FineStatus.Unpaid, fineDto.Status);
        Assert.Null(fineDto.PaidAt);

        await using (var db = NewDb())
        {
            Assert.Empty(await db.AuditLogs.Where(a => a.Action == AuditActions.FineCollected).ToListAsync());
        }

        // Khoản phạt Unpaid chặn kiểm tra thẻ mượn mới (BR-05, BR-16).
        var eligibilityResp = await client.GetAsync($"/api/readers/{Uri.EscapeDataString(_readerCode)}/eligibility");
        Assert.Equal(HttpStatusCode.Conflict, eligibilityResp.StatusCode);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, (await ErrorOf(eligibilityResp)).Code);
    }

    [Theory]
    [InlineData(ReturnCondition.Damaged, FineType.Damaged, CopyCondition.Damaged)]
    [InlineData(ReturnCondition.Lost, FineType.Lost, CopyCondition.Lost)]
    public async Task BE_303_FR_DESK_06_BR_06_BR_18_ReturnDamagedOrLostOverdue_WithdrawsCopy_CreatesTwoFines_AndAuditsCash(
        ReturnCondition condition,
        FineType expectedCompensationType,
        CopyCondition expectedCopyCondition)
    {
        var clock = new FakeTimeProvider(VnTime.At(2026, 12, 12, 9, 0));
        await using var timedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            }));

        // Trễ 2 ngày (10.000) + đền bù 100% giá 90.000 + 20.000 = 110.000 → tổng 120.000.
        var (book, copy, loan) = await SeedOpenLoanAsync(
            VnTime.At(2026, 11, 25, 9, 0),
            VnTime.At(2026, 12, 10, 9, 0),
            price: 90_000m);

        var response = await PostReturn(
            timedFactory.CreateClient().AsRole(UserRole.Librarian, _librarianId),
            loan.LoanId,
            condition,
            cashCollected: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ReturnLoanResponse>(Web))!;
        Assert.Equal(condition, body.Loan.ReturnCondition);
        Assert.Equal(2, body.Loan.OverdueDays);
        Assert.Equal(120_000m, body.Loan.FineAmount);
        Assert.Equal(2, body.Fines.Count);

        var overdueFine = Assert.Single(body.Fines, f => f.FineType == FineType.Overdue);
        Assert.Equal(2, overdueFine.OverdueDays);
        Assert.Equal(10_000m, overdueFine.Amount);

        var compFine = Assert.Single(body.Fines, f => f.FineType == expectedCompensationType);
        Assert.Null(compFine.OverdueDays);
        Assert.Equal(110_000m, compFine.Amount);

        await using var db = NewDb();
        var updatedCopy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copy.BookCopyId);
        Assert.Equal(CopyStatus.Withdrawn, updatedCopy.Status);
        Assert.Equal(expectedCopyCondition, updatedCopy.ConditionStatus);

        // BR-18: bản sao hỏng/mất không cộng lại vào AvailableCopies.
        var updatedBook = await db.Books.SingleAsync(b => b.BookId == book.BookId);
        Assert.Equal(0, updatedBook.AvailableCopies);

        var audits = await db.AuditLogs.Where(a => a.Action == AuditActions.FineCollected).ToListAsync();
        Assert.Equal(2, audits.Count);
    }

    [Fact]
    public async Task BE_303_BR_21_BR_44_Return_InactiveBookSucceeds_AndSecondReturnReturns409()
    {
        var now = DateTimeOffset.UtcNow;
        var (_, _, loan) = await SeedOpenLoanAsync(now.AddDays(-3), now.AddDays(11), isActiveBook: false);

        var first = await PostReturn(Librarian(), loan.LoanId, ReturnCondition.Good, false);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await PostReturn(Librarian(), loan.LoanId, ReturnCondition.Good, false);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ErrorOf(second)).Code);
    }

    // ================= Đồng thời trên PostgreSQL thật (AC-04, BR-09, BR-38) =================

    [Fact]
    public async Task BE_303_AC_04_BR_09_BR_38_ConcurrentReturnsOfSameLoan_One200_One409_StockIncrementedOnce()
    {
        var now = DateTimeOffset.UtcNow;
        var (book, copy, loan) = await SeedOpenLoanAsync(now.AddDays(-2), now.AddDays(12));
        var l1 = Librarian(_librarianId);
        var l2 = Librarian(_librarian2Id);

        var responses = await Concurrent.SendTogetherAsync(
            () => PostReturn(l1, loan.LoanId, ReturnCondition.Good, false),
            () => PostReturn(l2, loan.LoanId, ReturnCondition.Good, false));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, (await ErrorOf(conflict)).Code);

        await using var db = NewDb();
        var updatedBook = await db.Books.SingleAsync(b => b.BookId == book.BookId);
        Assert.Equal(1, updatedBook.AvailableCopies);
        Assert.Equal(updatedBook.TotalCopies, updatedBook.AvailableCopies);
        var updatedCopy = await db.BookCopies.SingleAsync(c => c.BookCopyId == copy.BookCopyId);
        Assert.Equal(CopyStatus.Available, updatedCopy.Status);
    }
}

