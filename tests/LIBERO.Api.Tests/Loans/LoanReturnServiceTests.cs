using System.Globalization;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Api.Tests.Reservations;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-303 (phần logic): xem trước trả sách theo barcode và xác nhận trả sách / tính phạt / cập nhật tồn kho
/// trên repository giả (không cần DB). Bao phủ FR-DESK-04…07, BR-05, BR-06, BR-09, BR-16…18, BR-21, BR-36, BR-38, AC-06, AC-08.
/// </summary>
public class LoanReturnServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 2, 0, 0, TimeSpan.Zero); // 09:00 giờ VN

    private readonly InMemoryReservationRepository _repo = new();
    private readonly FixedParametersProvider _parameters = new(BusinessParameters.Default);
    private readonly FakeTimeProvider _clock = new(T0);
    private readonly SpyAuditLogWriter _audit = new();
    private readonly LoanService _loans;
    private readonly ReservationService _reservations;

    public LoanReturnServiceTests()
    {
        _loans = new LoanService(_repo, _parameters, _clock, _audit);
        _reservations = new ReservationService(_repo, _parameters, _clock);
        _repo.AddReader(1);
        _repo.AddReader(2);
        _repo.AddBook(10, copyCount: 3, price: 120_000m); // copy 1, 2, 3
        _repo.AddBook(20, copyCount: 1, firstCopyId: 11, price: 80_000m); // copy 11
    }

    private sealed class SpyAuditLogWriter : IAuditLogWriter
    {
        public List<AuditEntry> Entries { get; } = [];

        /// <summary>Chỉ các dòng thu phạt: lập phiếu mượn (BR-36) cũng ghi audit nên <see cref="Entries"/> không chỉ có chúng.</summary>
        public List<AuditEntry> FineAudits => Entries.Where(e => e.Action == AuditActions.FineCollected).ToList();
        public void Add(AuditEntry entry) => Entries.Add(entry);
    }

    private static string Code(int readerId) => InMemoryReservationRepository.UserCodeOf(readerId);

    private async Task<LoanRecord> BorrowSingleAsync(int readerId = 1, int copyId = 1)
        => (await _loans.CreateAsync(Code(readerId), [copyId])).Value.Single();

    private static void AssertViolation(Result r, ViolationKind kind, string? code)
    {
        Assert.False(r.IsSuccess);
        Assert.Equal(kind, r.Violation!.Kind);
        Assert.Equal(code, r.Violation.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Violation.Message));
    }

    // ================= Xem trước theo barcode (FR-DESK-04, BR-17) =================

    [Fact]
    public async Task FR_DESK_04_Preview_OnTimeLoan_ReturnsZeroOverdueAndZeroProvisionalFine_PlusCompensation()
    {
        var loan = await BorrowSingleAsync();
        _clock.Now = loan.DueDate; // đúng hạn

        var preview = await _loans.PreviewReturnByBarcodeAsync("lb-000001"); // không phân biệt hoa thường

        Assert.True(preview.IsSuccess);
        Assert.Equal(loan.LoanId, preview.Value.Loan.LoanId);
        Assert.Equal(LoanStatus.Borrowed, preview.Value.EffectiveStatus);
        Assert.Equal(0, preview.Value.OverdueDays);
        Assert.Equal(0m, preview.Value.ProvisionalFine);
        Assert.Equal(120_000m, preview.Value.BookPrice);
        Assert.Equal(140_000m, preview.Value.CompensationAmount); // 100% giá + 20.000 đ (BR-06)
    }

    [Fact]
    public async Task FR_DESK_04_BR_17_Preview_OverdueBorrowedLoan_ComputesProvisionalFine_WithoutMutatingStatusOrCreatingFine()
    {
        var loan = await BorrowSingleAsync();
        _clock.Now = loan.DueDate.AddDays(3);

        var preview = await _loans.PreviewReturnByBarcodeAsync("LB-000001");

        Assert.True(preview.IsSuccess);
        Assert.Equal(LoanStatus.Overdue, preview.Value.EffectiveStatus);
        Assert.Equal(3, preview.Value.OverdueDays);
        Assert.Equal(15_000m, preview.Value.ProvisionalFine);
        // Chỉ đọc: không đổi trạng thái trong repo, không tạo Fine
        Assert.Equal(LoanStatus.Borrowed, _repo.Loans[loan.LoanId].Status);
        Assert.Empty(_repo.Fines);
    }

    [Fact]
    public async Task FR_DESK_04_Preview_MissingOrReturnedBarcode_ReturnsNotFound_BlankThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _loans.PreviewReturnByBarcodeAsync(" "));
        AssertViolation(await _loans.PreviewReturnByBarcodeAsync("LB-999999"), ViolationKind.NotFound, null);

        var loan = await BorrowSingleAsync();
        await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: true, collectedByLibrarianId: 99);
        AssertViolation(await _loans.PreviewReturnByBarcodeAsync("LB-000001"), ViolationKind.NotFound, null);
    }

    // ================= Trả sách Good (FR-DESK-05, BR-05, BR-09) =================

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FR_DESK_05_BR_05_BR_09_ReturnGoodOnDueDate_NoFine_RestoresCopyAndStock(bool cashCollected)
    {
        var loan = await BorrowSingleAsync();
        _clock.Now = loan.DueDate;
        Assert.Equal(2, _repo.Books[10].AvailableCopies);

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected, collectedByLibrarianId: 99);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.OverdueDays);
        Assert.Equal(0m, result.Value.TotalFine);
        Assert.Empty(result.Value.Fines);
        Assert.Equal(LoanStatus.Returned, result.Value.Loan.Status);
        Assert.Equal(_clock.Now, result.Value.Loan.ReturnDate);
        Assert.Equal(ReturnCondition.Good, result.Value.Loan.ReturnCondition);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(CopyCondition.Good, _repo.Copies[1].Condition);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Empty(_repo.Fines);
        Assert.Empty(_audit.FineAudits);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task D_05_ReturnGood_PreservesMinorDamageCondition_OnCopy()
    {
        _repo.Copies[1].Condition = CopyCondition.MinorDamage;
        var loan = await BorrowSingleAsync();

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 99);

        Assert.True(result.IsSuccess);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(CopyCondition.MinorDamage, _repo.Copies[1].Condition);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task AC_06_BR_05_D_05_OverdueBoundary_VietnamCalendar_NoFineSameVnDay_OneDayFineNextVnDay()
    {
        // DueDate = 2026-12-10 23:00 giờ VN (= 16:00 UTC)
        var borrowed = VnTime.At(2026, 11, 26, 23, 0);
        _clock.Now = borrowed;
        var loan = await BorrowSingleAsync();
        Assert.Equal(VnTime.At(2026, 12, 10, 23, 0), loan.DueDate);

        // Trả lúc 23:59 giờ VN cùng ngày 10/12 → 0 ngày trễ
        _clock.Now = VnTime.At(2026, 12, 10, 23, 59);
        var previewSameDay = await _loans.PreviewReturnByBarcodeAsync("LB-000001");
        Assert.Equal(0, previewSameDay.Value.OverdueDays);
        Assert.Equal(0m, previewSameDay.Value.ProvisionalFine);

        // Sang 00:01 giờ VN ngày 11/12 → 1 ngày trễ = 5.000 đ
        _clock.Now = VnTime.At(2026, 12, 11, 0, 1);
        var returned = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: true, collectedByLibrarianId: 99);
        Assert.True(returned.IsSuccess);
        Assert.Equal(1, returned.Value.OverdueDays);
        Assert.Equal(5_000m, returned.Value.TotalFine);
    }

    // ================= Phạt quá hạn & thu tiền mặt / ghi nợ (BR-05, BR-16, BR-36) =================

    [Fact]
    public async Task AC_06_BR_05_BR_16_ReturnOverdue_CashNotCollected_CreatesUnpaidFine_AndBlocksFutureBorrowAndReservation()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _clock.Now = loan.DueDate.AddDays(4);

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 99);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value.OverdueDays);
        Assert.Equal(20_000m, result.Value.TotalFine);
        var fine = Assert.Single(result.Value.Fines);
        Assert.Equal(FineType.Overdue, fine.FineType);
        Assert.Equal(4, fine.OverdueDays);
        Assert.Equal(20_000m, fine.Amount);
        Assert.Equal(FineStatus.Unpaid, fine.Status);
        Assert.Null(fine.PaidAt);
        Assert.Null(fine.CollectedBy);
        Assert.Null(fine.PaymentMethod);
        Assert.Empty(_audit.FineAudits); // chưa thu tiền nên chưa ghi Audit thu phạt

        // Độc giả đang nợ 20.000 đ nên bị chặn mượn mới và đặt giữ (BR-05)
        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);
        AssertViolation(await _loans.CreateAsync(Code(1), [2]), ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);
        AssertViolation(await _reservations.CreateAsync(1, 10), ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_07_BR_16_BR_36_ReturnOverdue_CashCollected_CreatesPaidFine_RecordsAudit_ReaderCanBorrowAgain()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _clock.Now = loan.DueDate.AddDays(2);

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: true, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(10_000m, result.Value.TotalFine);
        var fine = Assert.Single(result.Value.Fines);
        Assert.Equal(FineStatus.Paid, fine.Status);
        Assert.Equal(_clock.Now, fine.PaidAt);
        Assert.Equal(88, fine.CollectedBy);
        Assert.Equal("Cash", fine.PaymentMethod);

        var audit = Assert.Single(_audit.FineAudits);
        Assert.Equal(AuditActions.FineCollected, audit.Action);
        Assert.Equal("Fine", audit.EntityType);
        Assert.Equal(fine.FineId.ToString(CultureInfo.InvariantCulture), audit.EntityId);
        Assert.Equal(88, audit.ActorUserId);

        var detailsJson = JsonSerializer.Serialize(audit.Details, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var doc = JsonDocument.Parse(detailsJson);
        Assert.Equal("Unpaid", doc.RootElement.GetProperty("before").GetProperty("status").GetString());
        Assert.Equal("Paid", doc.RootElement.GetProperty("after").GetProperty("status").GetString());
        Assert.Equal(10_000m, doc.RootElement.GetProperty("after").GetProperty("amount").GetDecimal());

        Assert.True((await _loans.CheckEligibilityAsync(Code(1))).IsSuccess);
        Assert.True((await _loans.CreateAsync(Code(1), [2])).IsSuccess);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_07_BR_36_ReturnOverdueAndDamaged_CashCollected_RecordsOneFineAuditPerFineWithBeforeAfter()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _clock.Now = loan.DueDate.AddDays(2);

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Damaged, cashCollected: true, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Fines.Count);
        Assert.Equal(2, _audit.FineAudits.Count);

        foreach (var fine in result.Value.Fines)
        {
            var entry = Assert.Single(_audit.FineAudits, e => e.EntityId == fine.FineId.ToString(CultureInfo.InvariantCulture));
            Assert.Equal(AuditActions.FineCollected, entry.Action);
            Assert.Equal("Fine", entry.EntityType);
            Assert.Equal(88, entry.ActorUserId);

            using var doc = JsonDocument.Parse(JsonSerializer.Serialize(entry.Details, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            Assert.Equal("Unpaid", doc.RootElement.GetProperty("before").GetProperty("status").GetString());
            Assert.Equal("Paid", doc.RootElement.GetProperty("after").GetProperty("status").GetString());
            Assert.Equal(fine.Amount, doc.RootElement.GetProperty("after").GetProperty("amount").GetDecimal());
        }
    }

    // ================= Hỏng / Mất & kết hợp quá hạn (BR-06, BR-18, AC-08) =================

    [Theory]
    [InlineData(ReturnCondition.Damaged, FineType.Damaged, CopyCondition.Damaged)]
    [InlineData(ReturnCondition.Lost, FineType.Lost, CopyCondition.Lost)]
    public async Task AC_08_BR_06_BR_18_ReturnDamagedOrLost_OnTime_WithdrawsCopyWithoutRestoringStock_CreatesCompensationFine(
        ReturnCondition condition, FineType expectedFineType, CopyCondition expectedCopyCondition)
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);

        var result = await _loans.ReturnAsync(loan.LoanId, condition, cashCollected: true, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.OverdueDays);
        Assert.Equal(140_000m, result.Value.TotalFine); // 120.000 + 20.000
        var fine = Assert.Single(result.Value.Fines);
        Assert.Equal(expectedFineType, fine.FineType);
        Assert.Equal(0, fine.OverdueDays);
        Assert.Equal(140_000m, fine.Amount);
        Assert.Equal(FineStatus.Paid, fine.Status);

        Assert.Equal(CopyStatus.Withdrawn, _repo.Copies[1].Status);
        Assert.Equal(expectedCopyCondition, _repo.Copies[1].Condition);
        Assert.Equal(2, _repo.Books[10].AvailableCopies); // BR-18: không cộng lại tồn
        Assert.Equal(3, _repo.Books[10].TotalCopies);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_06_BR_05_BR_06_ReturnOverdueAndLost_CreatesBothOverdueAndLostFines()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 11); // sách 20 giá 80.000 đ
        _clock.Now = loan.DueDate.AddDays(3); // trễ 3 ngày = 15.000 đ; mất = 80.000 + 20.000 = 100.000 đ

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Lost, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.OverdueDays);
        Assert.Equal(115_000m, result.Value.TotalFine);
        Assert.Equal(2, result.Value.Fines.Count);
        Assert.Contains(result.Value.Fines, f => f.FineType == FineType.Overdue && f.OverdueDays == 3 && f.Amount == 15_000m && f.Status == FineStatus.Unpaid);
        Assert.Contains(result.Value.Fines, f => f.FineType == FineType.Lost && f.OverdueDays == 0 && f.Amount == 100_000m && f.Status == FineStatus.Unpaid);
        Assert.Equal(115_000m, _repo.Readers[1].UnpaidFineAmount);
        Assert.Equal(CopyStatus.Withdrawn, _repo.Copies[11].Status);
        Assert.Equal(0, _repo.Books[20].AvailableCopies);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    // ================= Lỗi, biên, khóa & rollback (BR-21, BR-35, BR-38) =================

    [Fact]
    public async Task BR_21_Return_DeactivatedBookTitle_StillSucceeds()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _repo.Books[10].IsActive = false;

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.Returned, _repo.Loans[loan.LoanId].Status);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_35_Return_UsesCurrentFineRateAtReturnTime()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _parameters.Current = BusinessParameters.Default with { FineRate = 10_000m };
        _clock.Now = loan.DueDate.AddDays(2);

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(20_000m, result.Value.TotalFine);
    }

    [Fact]
    public async Task BR_43_BR_44_Return_UnknownOrAlreadyReturnedLoan_FailsCleanly()
    {
        AssertViolation(
            await _loans.ReturnAsync(999_999, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88),
            ViolationKind.NotFound, null);

        var loan = await BorrowSingleAsync();
        await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        var second = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);
        AssertViolation(second, ViolationKind.Conflict, ApiErrorCodes.LoanAlreadyReturned);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Empty(_repo.Fines);
    }

    [Fact]
    public async Task BR_38_Return_ConcurrentReturnBeforeLock_ReturnsLoanAlreadyReturned_AndRollsBack()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _clock.Now = loan.DueDate.AddDays(2);

        _repo.BeforeLockLoan = (repo, id) => repo.ExternalCommit(r =>
        {
            r.Loans[id].Status = LoanStatus.Returned;
            r.Loans[id].ReturnDate = _clock.Now.AddMinutes(-1);
            r.Loans[id].ReturnCondition = ReturnCondition.Good;
            r.Copies[1].Status = CopyStatus.Available;
            r.Books[10].AvailableCopies = 3;
        });

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanAlreadyReturned);
        Assert.Equal(1, _repo.Rollbacks);
        Assert.Empty(_repo.Fines);
    }

    [Fact]
    public async Task BR_38_Return_LocksInGlobalOrder_CopyThenLoanThenBook()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _repo.LockLog.Clear();

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(result.IsSuccess);
        Assert.Equal(["copies:1", $"loan:{loan.LoanId}", "books:10"], _repo.LockLog);
    }

    [Fact]
    public async Task BR_38_Return_SystemFailureWhileAddingFine_RollsBackLoanAndCopyAndStock()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _clock.Now = loan.DueDate.AddDays(2);
        _repo.ThrowOnAddFineAfter = 1; // tạo Fine thứ nhất (Overdue) rồi nổ ở Fine thứ hai (Lost)

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _loans.ReturnAsync(loan.LoanId, ReturnCondition.Lost, cashCollected: false, collectedByLibrarianId: 88));

        Assert.Equal(LoanStatus.Borrowed, _repo.Loans[loan.LoanId].Status);
        Assert.Null(_repo.Loans[loan.LoanId].ReturnDate);
        Assert.Null(_repo.Loans[loan.LoanId].ReturnCondition);
        Assert.Equal(CopyStatus.Borrowed, _repo.Copies[1].Status);
        Assert.Equal(CopyCondition.Good, _repo.Copies[1].Condition);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        Assert.Empty(_repo.Fines);
        Assert.Equal(0m, _repo.Readers[1].UnpaidFineAmount);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task BE_303_EndToEndFlow_ReserveConfirmBorrowAndReturn_KeepsInventoryConsistent()
    {
        // Độc giả 1 đặt giữ sách 10 -> Thủ thư xác nhận -> Mượn tại quầy -> Trả sách Good
        var reserved = (await _reservations.CreateAsync(1, 10)).Value;
        Assert.True((await _reservations.ConfirmAsync(reserved.ReservationId, 900)).IsSuccess);
        var borrowed = (await _loans.CreateAsync(Code(1), [reserved.BookCopyId])).Value.Single();

        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        var returned = await _loans.ReturnAsync(borrowed.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(returned.IsSuccess);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Equal(CopyStatus.Available, _repo.Copies[reserved.BookCopyId].Status);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    // ================= Các ca biên bổ sung (BE-303) =================

    [Fact]
    public async Task BR_17_PreviewAndReturn_AlreadyMarkedOverdueLoan_ComputesFineAndReturnsCleanly()
    {
        var loan = _repo.AddOpenLoan(1, T0.AddDays(-20), T0.AddDays(-6), LoanStatus.Overdue);
        var barcode = _repo.Copies[loan.BookCopyId].Barcode;

        var preview = await _loans.PreviewReturnByBarcodeAsync(barcode);
        Assert.True(preview.IsSuccess);
        Assert.Equal(LoanStatus.Overdue, preview.Value.EffectiveStatus);
        Assert.Equal(6, preview.Value.OverdueDays);
        Assert.Equal(30_000m, preview.Value.ProvisionalFine);

        var returned = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: true, collectedByLibrarianId: 88);
        Assert.True(returned.IsSuccess);
        Assert.Equal(LoanStatus.Returned, returned.Value.Loan.Status);
        Assert.Equal(6, returned.Value.OverdueDays);
        Assert.Equal(30_000m, returned.Value.TotalFine);
    }

    [Fact]
    public async Task BR_05_PreviewAndReturn_EarlyReturn_NoFine()
    {
        var loan = await BorrowSingleAsync();
        _clock.Now = loan.BorrowDate.AddDays(1);

        var preview = await _loans.PreviewReturnByBarcodeAsync("LB-000001");
        Assert.True(preview.IsSuccess);
        Assert.Equal(0, preview.Value.OverdueDays);
        Assert.Equal(0m, preview.Value.ProvisionalFine);

        var returned = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);
        Assert.True(returned.IsSuccess);
        Assert.Equal(0, returned.Value.OverdueDays);
        Assert.Equal(0m, returned.Value.TotalFine);
        Assert.Empty(returned.Value.Fines);
    }

    [Fact]
    public async Task BR_06_ReturnDamaged_ZeroPriceBook_StillCreatesProcessingFeeFine()
    {
        _repo.AddBook(30, copyCount: 1, firstCopyId: 21, price: 0m);
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 21);

        var returned = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Damaged, cashCollected: false, collectedByLibrarianId: 88);

        Assert.True(returned.IsSuccess);
        var fine = Assert.Single(returned.Value.Fines);
        Assert.Equal(20_000m, fine.Amount);
        Assert.Equal(CopyStatus.Withdrawn, _repo.Copies[21].Status);
    }

    [Fact]
    public async Task BR_39_Return_CopyNotBorrowedAtLock_ReturnsConcurrencyConflict_AndRollsBack()
    {
        var loan = await BorrowSingleAsync(readerId: 1, copyId: 1);
        _repo.Copies[1].Status = CopyStatus.Available; // giả lập bản sao đã lệch trạng thái

        var result = await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 88);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ConcurrencyConflict);
        Assert.Equal(1, _repo.Rollbacks);
        Assert.Equal(LoanStatus.Borrowed, _repo.Loans[loan.LoanId].Status);
    }

    [Fact]
    public async Task BR_35_Preview_UsesCurrentFineRate()
    {
        var loan = await BorrowSingleAsync();
        _clock.Now = loan.DueDate.AddDays(2);
        _parameters.Current = BusinessParameters.Default with { FineRate = 7_500m };

        var preview = await _loans.PreviewReturnByBarcodeAsync("LB-000001");

        Assert.True(preview.IsSuccess);
        Assert.Equal(15_000m, preview.Value.ProvisionalFine);
    }

    [Fact]
    public async Task BE_303_Return_InvalidArguments_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _loans.ReturnAsync(1, (ReturnCondition)99, cashCollected: false, collectedByLibrarianId: 88));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _loans.ReturnAsync(1, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 0));
    }
}

