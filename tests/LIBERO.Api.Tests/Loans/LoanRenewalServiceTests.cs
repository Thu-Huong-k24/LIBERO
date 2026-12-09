using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Api.Tests.Reservations;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-305 (phần logic): gia hạn phiếu mượn trên repository giả (không cần DB).
/// Bao phủ FR-REN-01, BR-03, BR-32, BR-38, BR-42, BR-43, BR-44, D-05, UC-12.
/// </summary>
public class LoanRenewalServiceTests
{
    private static readonly DateTimeOffset T0 = VnTime.At(2026, 12, 1, 9, 0);

    private readonly InMemoryReservationRepository _repo = new();
    private readonly FixedParametersProvider _parameters = new(BusinessParameters.Default);
    private readonly FakeTimeProvider _clock = new(T0);
    private readonly LoanService _loans;
    private readonly ReservationService _reservations;

    public LoanRenewalServiceTests()
    {
        _loans = new LoanService(_repo, _parameters, _clock);
        _reservations = new ReservationService(_repo, _parameters, _clock);
        _repo.AddReader(1);
        _repo.AddReader(2);
        _repo.AddBook(10, copyCount: 3, firstCopyId: 1); // copy 1, 2, 3
        _repo.AddBook(20, copyCount: 1, firstCopyId: 11); // copy 11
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

    [Fact]
    public async Task FR_REN_01_BR_03_BR_38_RenewEligibleLoan_ExtendsDueDateBy7Days_AndLocksInOrder()
    {
        var loan = await BorrowSingleAsync();
        var originalDue = loan.DueDate;
        _clock.Now = T0.AddDays(5);
        _repo.LockLog.Clear();

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(originalDue.AddDays(7), result.Value.DueDate);
        Assert.Equal(1, result.Value.RenewCount);
        Assert.Equal(LoanStatus.Borrowed, result.Value.Status);
        Assert.Equal(["reader:1", "copies:1", $"loan:{loan.LoanId}", $"books:{loan.BookId}"], _repo.LockLog);
        _repo.AssertLoansConsistent(BusinessParameters.Default.MaxBooks);
    }

    [Fact]
    public async Task BR_03_D_05_RenewOnExactDueDateInVietnamCalendar_Succeeds_NextDayFailsWithLoanOverdue()
    {
        var loan = await BorrowSingleAsync();
        var originalDue = loan.DueDate; // 2026-12-15 09:00 UTC+7

        // 23:30 cùng ngày DueDate (giờ VN) vẫn chưa quá hạn theo ngày lịch (OverdueDays = 0).
        _clock.Now = VnTime.At(2026, 12, 15, 23, 30);
        var sameDay = await _loans.RenewAsync(loan.LoanId, readerId: 1);
        Assert.True(sameDay.IsSuccess);
        Assert.Equal(originalDue.AddDays(7), sameDay.Value.DueDate);

        // Phiếu thứ 2 sang 00:05 ngày hôm sau -> quá hạn -> LOAN_OVERDUE, không đổi DueDate/RenewCount.
        _clock.Now = T0;
        var secondLoan = await BorrowSingleAsync(readerId: 2, copyId: 2);
        var secondDue = secondLoan.DueDate;
        _clock.Now = VnTime.At(2026, 12, 16, 0, 5);

        var nextDay = await _loans.RenewAsync(secondLoan.LoanId, readerId: 2);

        AssertViolation(nextDay, ViolationKind.Conflict, ApiErrorCodes.LoanOverdue);
        Assert.Equal(secondDue, _repo.Loans[secondLoan.LoanId].DueDate);
        Assert.Equal(0, _repo.Loans[secondLoan.LoanId].RenewCount);
    }

    [Fact]
    public async Task BR_03_SecondRenewal_ReturnsRenewalLimitReached_WithoutModifyingDueDate()
    {
        var loan = await BorrowSingleAsync();
        var first = await _loans.RenewAsync(loan.LoanId, readerId: 1);
        Assert.True(first.IsSuccess);
        var dueAfterFirst = first.Value.DueDate;

        var second = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        AssertViolation(second, ViolationKind.Conflict, ApiErrorCodes.RenewalLimitReached);
        Assert.Equal(dueAfterFirst, _repo.Loans[loan.LoanId].DueDate);
        Assert.Equal(1, _repo.Loans[loan.LoanId].RenewCount);
    }

    [Fact]
    public async Task BR_03_MarkedOverdueStatus_ReturnsLoanOverdue()
    {
        var loan = await BorrowSingleAsync();
        loan.Status = LoanStatus.Overdue;

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanOverdue);
        Assert.Equal(0, _repo.Loans[loan.LoanId].RenewCount);
    }

    [Fact]
    public async Task BR_03_ReaderHasUnpaidFines_ReturnsReaderHasUnpaidFines()
    {
        var loan = await BorrowSingleAsync();
        _repo.Readers[1].UnpaidFineAmount = 5_000m;

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);
        Assert.Equal(0, _repo.Loans[loan.LoanId].RenewCount);
    }

    [Theory]
    [InlineData(ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Confirmed)]
    public async Task BR_03_BookReservedByOtherReader_PendingOrConfirmed_ReturnsBookReservedByOthers(ReservationStatus status)
    {
        var loan = await BorrowSingleAsync();
        var created = await _reservations.CreateAsync(readerId: 2, bookId: 10);
        Assert.True(created.IsSuccess);
        if (status == ReservationStatus.Confirmed)
            Assert.True((await _reservations.ConfirmAsync(created.Value.ReservationId, actorUserId: 99)).IsSuccess);

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.BookReservedByOthers);
        Assert.Equal(0, _repo.Loans[loan.LoanId].RenewCount);
    }

    [Fact]
    public async Task BR_03_ExpiredCancelledRejectedOrOwnReservation_DoesNotBlockRenewal()
    {
        var loan = await BorrowSingleAsync();
        var originalDue = loan.DueDate;

        // Đơn của chính độc giả trên cùng đầu sách không chặn.
        var own = await _reservations.CreateAsync(readerId: 1, bookId: 10);
        Assert.True(own.IsSuccess);

        // Đơn của người khác nhưng đã hủy không chặn.
        var otherCancelled = await _reservations.CreateAsync(readerId: 2, bookId: 10);
        Assert.True(otherCancelled.IsSuccess);
        Assert.True((await _reservations.CancelAsync(readerId: 2, otherCancelled.Value.ReservationId)).IsSuccess);

        // Đơn của người khác nhưng đã quá hạn (job chưa quét) không chặn.
        _repo.Reservations[900] = new ReservationRecord
        {
            ReservationId = 900,
            Code = "RS-0900",
            ReaderId = 2,
            BookId = 10,
            BookCopyId = 3,
            Status = ReservationStatus.Pending,
            ReservedAt = T0.AddDays(-5),
            ExpiresAt = _clock.Now.AddMinutes(-1)
        };

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(originalDue.AddDays(7), result.Value.DueDate);
        Assert.Equal(1, result.Value.RenewCount);
    }

    [Fact]
    public async Task BR_03_ReturnedLoan_ReturnsLoanAlreadyReturned()
    {
        var loan = await BorrowSingleAsync();
        Assert.True((await _loans.ReturnAsync(loan.LoanId, ReturnCondition.Good, cashCollected: false, collectedByLibrarianId: 99)).IsSuccess);

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 1);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanAlreadyReturned);
    }

    [Fact]
    public async Task BR_32_BR_42_OtherReader_ReturnsForbidden_WithoutLockingOrMutating()
    {
        var loan = await BorrowSingleAsync(readerId: 1);
        var originalDue = loan.DueDate;
        _repo.LockLog.Clear();

        var result = await _loans.RenewAsync(loan.LoanId, readerId: 2);

        AssertViolation(result, ViolationKind.Forbidden, code: null);
        Assert.Empty(_repo.LockLog);
        Assert.Equal(originalDue, _repo.Loans[loan.LoanId].DueDate);
        Assert.Equal(0, _repo.Loans[loan.LoanId].RenewCount);
    }

    [Fact]
    public async Task BR_43_MissingLoan_ReturnsNotFound()
    {
        var result = await _loans.RenewAsync(99999, readerId: 1);
        AssertViolation(result, ViolationKind.NotFound, code: null);
    }

    [Fact]
    public async Task BR_03_ViolationPriority_MatchesRenewalRulesOrder()
    {
        var loan = await BorrowSingleAsync();
        loan.RenewCount = 1;
        _clock.Now = loan.DueDate.AddDays(2);
        _repo.Readers[1].UnpaidFineAmount = 10_000m;
        await _reservations.CreateAsync(readerId: 2, bookId: 10);

        // (1) RenewCount thắng trước Overdue/Fines/Reserved
        AssertViolation(await _loans.RenewAsync(loan.LoanId, readerId: 1), ViolationKind.Conflict, ApiErrorCodes.RenewalLimitReached);

        // (2) Overdue thắng trước Fines/Reserved
        _repo.Loans[loan.LoanId].RenewCount = 0;
        AssertViolation(await _loans.RenewAsync(loan.LoanId, readerId: 1), ViolationKind.Conflict, ApiErrorCodes.LoanOverdue);

        // (3) Fines thắng trước Reserved
        _clock.Now = loan.DueDate;
        AssertViolation(await _loans.RenewAsync(loan.LoanId, readerId: 1), ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);

        // (4) Chỉ còn Reserved
        _repo.Readers[1].UnpaidFineAmount = 0m;
        AssertViolation(await _loans.RenewAsync(loan.LoanId, readerId: 1), ViolationKind.Conflict, ApiErrorCodes.BookReservedByOthers);
    }
}

