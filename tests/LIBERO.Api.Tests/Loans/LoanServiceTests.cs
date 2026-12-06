using LIBERO.Api.Persistence;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Reservations;
using LIBERO.Api.Tests.Domain;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Api.Tests.Reservations;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Loans;

/// <summary>
/// BE-302 (phần logic): kiểm tra điều kiện mượn và lập phiếu mượn trên repository giả (không DB), dùng chung dữ liệu với
/// <see cref="ReservationService"/> để chạy được luồng đặt giữ → xác nhận → mượn (BR-13).
/// Test đồng thời trên PostgreSQL thật (hai request cùng lúc) là việc của BE-311.
/// </summary>
public class LoanServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 2, 0, 0, TimeSpan.Zero); // 09:00 ngày 07/12 giờ Việt Nam

    private readonly InMemoryReservationRepository _repo = new();
    private readonly FixedParametersProvider _parameters = new(BusinessParameters.Default);
    private readonly FakeTimeProvider _clock = new(T0);
    private readonly LoanService _loans;
    private readonly ReservationService _reservations;

    public LoanServiceTests()
    {
        _loans = new LoanService(_repo, _parameters, _clock);
        _reservations = new ReservationService(_repo, _parameters, _clock);
        _repo.AddReader(1);
        _repo.AddReader(2);
        _repo.AddBook(10, copyCount: 3);                  // bản sao 1, 2, 3
        _repo.AddBook(20, copyCount: 2, firstCopyId: 11); // bản sao 11, 12
        _repo.AddBook(30, copyCount: 1, firstCopyId: 21); // bản sao 21
        _repo.AddBook(40, copyCount: 6, firstCopyId: 31); // bản sao 31…36, để thử biên hạn mức
    }

    private static string Code(int readerId) => InMemoryReservationRepository.UserCodeOf(readerId);

    private Task<Result<IReadOnlyList<LoanRecord>>> Borrow(int reader, params int[] copyIds)
        => _loans.CreateAsync(Code(reader), copyIds);

    private static void AssertViolation(Result r, ViolationKind kind, string? code)
    {
        Assert.False(r.IsSuccess);
        Assert.Equal(kind, r.Violation!.Kind);
        Assert.Equal(code, r.Violation.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Violation.Message));
    }

    /// <summary>Số phiếu mở đã có của độc giả (mỗi phiếu một bản sao riêng, ngoài các sách của test).</summary>
    private void GiveOpenLoans(int readerId, int count)
    {
        for (var i = 0; i < count; i++)
            _repo.AddOpenLoan(readerId, T0.AddDays(-1), T0.AddDays(13));
    }

    private void AssertNothingChanged(int expectedLoans = 0)
    {
        Assert.Equal(expectedLoans, _repo.Loans.Count);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    // ================= Kiểm tra thẻ (BR-07, BR-12, D-04) =================

    [Fact]
    public async Task FR_DESK_01_BR_12_Eligibility_EligibleReader_ReturnsNameCountAndMax()
    {
        GiveOpenLoans(1, 2);

        var result = await _loans.CheckEligibilityAsync(Code(1));

        Assert.True(result.IsSuccess);
        Assert.Equal("Độc giả 1", result.Value.Reader.FullName);
        Assert.Equal(Code(1), result.Value.Reader.UserCode);
        Assert.Equal(2, result.Value.ActiveLoanCount);
        Assert.Equal(5, result.Value.MaxLoans);
        Assert.Equal(3, result.Value.MaximumAdditionalBooks); // BR-12: 5 − 2 − 0
    }

    [Fact]
    public async Task FR_DESK_01_Eligibility_UnknownUserCode_IsNotFound()
    {
        var result = await _loans.CheckEligibilityAsync("khong-co");

        AssertViolation(result, ViolationKind.NotFound, null);
    }

    [Fact]
    public async Task FR_DESK_01_Eligibility_BlankUserCode_IsAnArgumentError()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _loans.CheckEligibilityAsync(" "));
    }

    public enum Ineligible { Locked, UnpaidFines, OverdueLoan, LimitReached }

    private void MakeIneligible(int readerId, Ineligible why)
    {
        switch (why)
        {
            case Ineligible.Locked: _repo.Readers[readerId].Status = UserStatus.Locked; break;
            case Ineligible.UnpaidFines: _repo.Readers[readerId].UnpaidFineAmount = 15_000m; break;
            case Ineligible.OverdueLoan: _repo.AddOpenLoan(readerId, T0.AddDays(-20), T0.AddDays(-6), LoanStatus.Overdue); break;
            case Ineligible.LimitReached: GiveOpenLoans(readerId, 5); break;
        }
    }

    private static string CodeFor(Ineligible why) => why switch
    {
        Ineligible.Locked => ApiErrorCodes.AccountLocked,
        Ineligible.UnpaidFines => ApiErrorCodes.ReaderHasUnpaidFines,
        Ineligible.OverdueLoan => ApiErrorCodes.ReaderHasOverdueLoans,
        _ => ApiErrorCodes.LoanLimitExceeded
    };

    [Theory]
    [InlineData(Ineligible.Locked)]
    [InlineData(Ineligible.UnpaidFines)]
    [InlineData(Ineligible.OverdueLoan)]
    [InlineData(Ineligible.LimitReached)]
    public async Task FR_DESK_01_BR_07_D_04_Eligibility_IneligibleReader_Is409_WithTheMatchingCode(Ineligible why)
    {
        MakeIneligible(1, why);

        var result = await _loans.CheckEligibilityAsync(Code(1));

        AssertViolation(result, ViolationKind.Conflict, CodeFor(why)); // 409 kể cả tài khoản khóa (D-04), khác đặt giữ (403)
    }

    [Fact]
    public async Task FR_DESK_01_D_04_Eligibility_ChecksInTheFixedOrder_Locked_Fines_Overdue_Limit()
    {
        foreach (var why in Enum.GetValues<Ineligible>()) MakeIneligible(1, why);

        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.AccountLocked);

        _repo.Readers[1].Status = UserStatus.Active;
        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);

        _repo.Readers[1].UnpaidFineAmount = 0;
        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.ReaderHasOverdueLoans);

        foreach (var overdue in _repo.Loans.Values.Where(l => l.Status == LoanStatus.Overdue).ToList())
            overdue.Status = LoanStatus.Returned;
        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded);
    }

    [Fact]
    public async Task FR_DESK_01_BR_01_Eligibility_ReturnedLoansAreNotCounted()
    {
        GiveOpenLoans(1, 2);
        _repo.AddOpenLoan(1, T0.AddDays(-30), T0.AddDays(-16)).Status = LoanStatus.Returned;

        var result = await _loans.CheckEligibilityAsync(Code(1));

        Assert.Equal(2, result.Value.ActiveLoanCount);
    }

    [Fact]
    public async Task FR_DESK_01_BR_17_Eligibility_BorrowedLoanPastDueDate_CountsAsOverdue_EvenIfTheJobHasNotRun()
    {
        // Đến hạn hôm qua (06/12 20:00 giờ VN), nay 07/12 09:00: đã sang ngày lịch kế tiếp nhưng job chưa đổi trạng thái.
        _repo.AddOpenLoan(1, T0.AddDays(-14), VnTime.At(2026, 12, 6, 20), LoanStatus.Borrowed);

        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.ReaderHasOverdueLoans);
        AssertViolation(await Borrow(1, 1), ViolationKind.Conflict, ApiErrorCodes.ReaderHasOverdueLoans);
    }

    [Fact]
    public async Task FR_DESK_01_BR_05_BR_17_Eligibility_LoanDueEarlierTodayIsNotOverdueYet()
    {
        // Đến hạn 01:00 hôm nay, nay 09:00 cùng ngày lịch Việt Nam: chưa quá hạn (BR-05), vẫn mượn tiếp được.
        _repo.AddOpenLoan(1, T0.AddDays(-14), VnTime.At(2026, 12, 7, 1), LoanStatus.Borrowed);

        Assert.True((await _loans.CheckEligibilityAsync(Code(1))).IsSuccess);
        Assert.True((await Borrow(1, 1)).IsSuccess);
    }

    [Fact]
    public async Task FR_DESK_01_BR_35_Eligibility_UsesTheCurrentMaxBooksParameter()
    {
        GiveOpenLoans(1, 2);
        _parameters.Current = BusinessParameters.Default with { MaxBooks = 2 };

        AssertViolation(await _loans.CheckEligibilityAsync(Code(1)), ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded);

        _parameters.Current = BusinessParameters.Default with { MaxBooks = 3 };
        var result = await _loans.CheckEligibilityAsync(Code(1));
        Assert.Equal(3, result.Value.MaxLoans);
        Assert.Equal(1, result.Value.MaximumAdditionalBooks);
    }

    // ================= Lập phiếu: đường thành công =================

    [Fact]
    public async Task FR_DESK_02_BR_02_BR_09_Create_AvailableCopy_MakesBorrowedLoan_DueIn14Days_AndDecrementsStock()
    {
        var result = await Borrow(1, 1);

        Assert.True(result.IsSuccess);
        var loan = Assert.Single(result.Value);
        Assert.Equal(1, loan.ReaderId);
        Assert.Equal(1, loan.BookCopyId);
        Assert.Equal(10, loan.BookId);
        Assert.Equal(LoanStatus.Borrowed, loan.Status);
        Assert.Equal(T0, loan.BorrowDate);
        Assert.Equal(T0.AddDays(14), loan.DueDate);           // BR-02
        Assert.Equal(0, loan.RenewCount);
        Assert.Null(loan.ReservationId);
        Assert.Matches(@"^TX-\d{4}$", loan.Code);
        Assert.Equal(CopyStatus.Borrowed, _repo.Copies[1].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);      // BR-09: −1
        Assert.Equal(3, _repo.Books[10].TotalCopies);
        Assert.Contains(loan.LoanId, _repo.Loans.Keys);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_35_Create_DueDateUsesTheLoanDaysOfTheMoment_NotRetroactive()
    {
        var first = (await Borrow(1, 1)).Value.Single();
        _parameters.Current = BusinessParameters.Default with { LoanDays = 10 };
        var second = (await Borrow(1, 2)).Value.Single();

        Assert.Equal(T0.AddDays(14), first.DueDate);
        Assert.Equal(T0.AddDays(10), second.DueDate);
        Assert.Equal(T0.AddDays(14), _repo.Loans[first.LoanId].DueDate); // phiếu cũ không đổi theo tham số mới
    }

    [Fact]
    public async Task FR_DESK_02_BR_38_Create_WholeCartInOneTransaction_KeepsRequestOrder_AndLocksInTheFixedOrder()
    {
        var result = await Borrow(1, 21, 11, 2); // quét lộn xộn, ba đầu sách khác nhau

        Assert.True(result.IsSuccess);
        Assert.Equal([21, 11, 2], result.Value.Select(l => l.BookCopyId)); // trả về đúng thứ tự giỏ
        Assert.Equal(1, _repo.Commits);                                     // một transaction cho cả giỏ
        Assert.Equal(0, _repo.Rollbacks);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        Assert.Equal(1, _repo.Books[20].AvailableCopies);
        Assert.Equal(0, _repo.Books[30].AvailableCopies);
        Assert.Equal(3, result.Value.Select(l => l.Code).Distinct().Count());

        // Độc giả → bản sao → đầu sách. Việc sắp tăng dần trong từng nhóm là hợp đồng của repository (bản DB dùng
        // RowLockExtensions, đã có test trên PostgreSQL thật ở RowLockTests); service chỉ chịu trách nhiệm thứ tự giữa các nhóm.
        Assert.Equal(["reader:1", "copies:2,11,21", "books:10,20,30"], _repo.LockLog);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_01_Create_TwoCopiesOfTheSameBook_DecrementsStockByTwo()
    {
        var result = await Borrow(1, 3, 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _repo.Books[10].AvailableCopies);
        Assert.Equal(["reader:1", "copies:1,3", "books:10"], _repo.LockLog);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_D_05_Create_MinorDamageCopy_CanBeBorrowed()
    {
        _repo.Copies[1].Condition = CopyCondition.MinorDamage;

        Assert.True((await Borrow(1, 1)).IsSuccess);
    }

    // ================= BR-07, BR-01: điều kiện của độc giả khi lập phiếu =================

    [Theory]
    [InlineData(0, 5, true)]   // vừa đủ hạn mức
    [InlineData(0, 6, false)]  // vượt 1
    [InlineData(4, 1, true)]   // đang mượn 4, thêm 1 = 5
    [InlineData(4, 2, false)]  // đang mượn 4, thêm 2 = 6
    [InlineData(5, 1, false)]  // đã đủ 5
    public async Task FR_DESK_02_BR_01_BR_12_Create_LimitBoundary(int alreadyBorrowed, int requested, bool allowed)
    {
        GiveOpenLoans(1, alreadyBorrowed);
        var copyIds = Enumerable.Range(31, requested).ToArray(); // sách 40 có 6 bản sao

        var result = await Borrow(1, copyIds);

        if (allowed)
        {
            Assert.Equal(requested, result.Value.Count);
            Assert.Equal(6 - requested, _repo.Books[40].AvailableCopies);
        }
        else
        {
            AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded);
            Assert.Equal(6, _repo.Books[40].AvailableCopies);
            Assert.All(copyIds, id => Assert.Equal(CopyStatus.Available, _repo.Copies[id].Status));
        }
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Theory]
    [InlineData(Ineligible.Locked)]
    [InlineData(Ineligible.UnpaidFines)]
    [InlineData(Ineligible.OverdueLoan)]
    [InlineData(Ineligible.LimitReached)]
    public async Task FR_DESK_02_BR_07_D_04_Create_IneligibleReader_Is409_AndChangesNothing(Ineligible why)
    {
        MakeIneligible(1, why);
        var loansBefore = _repo.Loans.Count;

        var result = await Borrow(1, 1);

        AssertViolation(result, ViolationKind.Conflict, CodeFor(why));
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Equal(1, _repo.Rollbacks);
        AssertNothingChanged(loansBefore);
    }

    [Fact]
    public async Task FR_DESK_02_Create_UnknownReader_IsNotFound()
    {
        var result = await _loans.CreateAsync("khong-co", [1]);

        AssertViolation(result, ViolationKind.NotFound, null);
        AssertNothingChanged();
    }

    [Fact]
    public async Task FR_DESK_02_Create_ReaderWithInactiveReaderAccount_OnlyLockedStatusBlocks_ActiveIsFine()
    {
        _repo.Readers[2].Status = UserStatus.Locked;

        Assert.True((await Borrow(1, 1)).IsSuccess); // khóa độc giả khác không ảnh hưởng
        AssertViolation(await Borrow(2, 2), ViolationKind.Conflict, ApiErrorCodes.AccountLocked);
    }

    // ================= BR-07 điều kiện 1: trạng thái bản sao =================

    [Fact]
    public async Task FR_DESK_02_Create_UnknownCopy_IsNotFound_AndTheWholeCartIsRejected()
    {
        var result = await Borrow(1, 1, 99_999);

        AssertViolation(result, ViolationKind.NotFound, null);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        AssertNothingChanged();
    }

    public enum BadCopy { Borrowed, Withdrawn, ReservedWithoutOpenReservation, DamagedCondition, LostCondition }

    [Theory]
    [InlineData(BadCopy.Borrowed)]
    [InlineData(BadCopy.Withdrawn)]
    [InlineData(BadCopy.ReservedWithoutOpenReservation)]
    [InlineData(BadCopy.DamagedCondition)]
    [InlineData(BadCopy.LostCondition)]
    public async Task FR_DESK_02_BR_07_Create_CopyNotBorrowable_Is409_AndRollsBackTheValidCopiesToo(BadCopy bad)
    {
        var copy = _repo.Copies[2];
        switch (bad)
        {
            case BadCopy.Borrowed: copy.Status = CopyStatus.Borrowed; break;
            case BadCopy.Withdrawn: copy.Status = CopyStatus.Withdrawn; break;
            case BadCopy.ReservedWithoutOpenReservation: copy.Status = CopyStatus.Reserved; break;
            case BadCopy.DamagedCondition: copy.Condition = CopyCondition.Damaged; break;
            case BadCopy.LostCondition: copy.Condition = CopyCondition.Lost; break;
        }
        var statusBefore = copy.Status;

        var result = await Borrow(1, 1, 2); // bản 1 hợp lệ, bản 2 không

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status); // không phiếu nào được tạo (UC-10 [E6])
        Assert.Equal(statusBefore, copy.Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Equal(1, _repo.Rollbacks);
        Assert.Empty(_repo.Loans);
    }

    [Fact]
    public async Task FR_DESK_02_BR_21_Create_InactiveBook_IsNotFound_AndChangesNothing()
    {
        _repo.Books[10].IsActive = false;

        var result = await Borrow(1, 1);

        AssertViolation(result, ViolationKind.NotFound, null);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        AssertNothingChanged();
    }

    // ================= BR-13: mượn từ đơn đặt giữ =================

    private async Task<ReservationRecord> ConfirmedReservation(int readerId, int bookId)
    {
        var r = (await _reservations.CreateAsync(readerId, bookId)).Value;
        Assert.True((await _reservations.ConfirmAsync(r.ReservationId, 900)).IsSuccess);
        return _repo.Reservations[r.ReservationId];
    }

    [Fact]
    public async Task FR_DESK_02_BR_13_BR_09_Create_FromOwnConfirmedReservation_CompletesIt_AndDoesNotDecrementStockAgain()
    {
        var reservation = await ConfirmedReservation(1, 10); // giữ bản 1, tồn 3 → 2
        Assert.Equal(2, _repo.Books[10].AvailableCopies);

        var result = await Borrow(1, reservation.BookCopyId);

        var loan = Assert.Single(result.Value);
        Assert.Equal(reservation.ReservationId, loan.ReservationId);       // D-03: ghi Loans.ReservationId
        Assert.Equal(ReservationStatus.Completed, _repo.Reservations[reservation.ReservationId].Status);
        Assert.Equal(T0, _repo.Reservations[reservation.ReservationId].ProcessedAt);
        Assert.Equal(CopyStatus.Borrowed, _repo.Copies[reservation.BookCopyId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);                  // BR-09: không trừ lần hai
        var lockLog = _repo.LockLog;
        Assert.True(lockLog.LastIndexOf($"reservation:{reservation.ReservationId}") > lockLog.LastIndexOf($"copies:{reservation.BookCopyId}"));
        Assert.True(lockLog.LastIndexOf($"books:{reservation.BookId}") > lockLog.LastIndexOf($"reservation:{reservation.ReservationId}")); // bản sao → đơn → đầu sách
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    public enum NotBorrowableReservation { Pending, OtherReadersConfirmed, ExpiredButJobNotRun }

    [Theory]
    [InlineData(NotBorrowableReservation.Pending)]
    [InlineData(NotBorrowableReservation.OtherReadersConfirmed)]
    [InlineData(NotBorrowableReservation.ExpiredButJobNotRun)]
    public async Task FR_DESK_02_BR_13_Create_ReservedCopy_NotBorrowableByThisReader_Is409_AndChangesNothing(NotBorrowableReservation kind)
    {
        ReservationRecord reservation;
        switch (kind)
        {
            case NotBorrowableReservation.Pending: // BR-13: phải là đơn Confirmed
                reservation = (await _reservations.CreateAsync(1, 10)).Value;
                break;
            case NotBorrowableReservation.OtherReadersConfirmed:
                reservation = await ConfirmedReservation(2, 10);
                break;
            default:
                reservation = await ConfirmedReservation(1, 10);
                _clock.Now = reservation.ExpiresAt.AddSeconds(1); // BR-04: quá hạn giữ nhưng job chưa chạy
                break;
        }
        var snapshotStatus = _repo.Reservations[reservation.ReservationId].Status;

        var result = await Borrow(1, reservation.BookCopyId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[reservation.BookCopyId].Status);
        Assert.Equal(snapshotStatus, _repo.Reservations[reservation.ReservationId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        AssertNothingChanged();
    }

    [Fact]
    public async Task FR_DESK_02_BR_04_BR_13_Create_ReservationBoundary_ExactlyAtExpiresAtIsStillBorrowable_OneSecondLaterIsNot()
    {
        var reservation = await ConfirmedReservation(1, 10);

        _clock.Now = reservation.ExpiresAt;
        Assert.True((await Borrow(1, reservation.BookCopyId)).IsSuccess);

        var other = await ConfirmedReservation(2, 20);
        _clock.Now = other.ExpiresAt.AddSeconds(1);
        AssertViolation(await Borrow(2, other.BookCopyId), ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
    }

    [Theory]
    [InlineData(CopyCondition.Damaged)]
    [InlineData(CopyCondition.Lost)]
    public async Task FR_DESK_02_BR_07_BR_13_Create_FromConfirmedReservation_CopyTurnedUnusableAfterReserving_Is409(CopyCondition condition)
    {
        // Review M1: nhánh Reserved cũng phải kiểm tình trạng bản sao như nhánh Available (D-05).
        var reservation = await ConfirmedReservation(1, 10);
        _repo.Copies[reservation.BookCopyId].Condition = condition;

        var result = await Borrow(1, reservation.BookCopyId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[reservation.BookCopyId].Status);
        Assert.Equal(ReservationStatus.Confirmed, _repo.Reservations[reservation.ReservationId].Status);
        AssertNothingChanged();
    }

    [Fact]
    public async Task FR_DESK_02_BR_13_Create_FromConfirmedReservation_MinorDamageIsStillBorrowable()
    {
        var reservation = await ConfirmedReservation(1, 10);
        _repo.Copies[reservation.BookCopyId].Condition = CopyCondition.MinorDamage;

        Assert.True((await Borrow(1, reservation.BookCopyId)).IsSuccess);
    }

    [Fact]
    public async Task FR_DESK_02_BR_04_BR_13_Create_ExpiryCheckUsesTheClockAfterTheLocks()
    {
        // Review L1: đơn quá hạn giữ trong lúc chờ khóa thì không được mượn.
        var reservation = await ConfirmedReservation(1, 10);
        _repo.BeforeLockCopyIds = (_, _) => _clock.Now = reservation.ExpiresAt.AddSeconds(1);

        var result = await Borrow(1, reservation.BookCopyId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
        AssertNothingChanged();
    }

    [Fact]
    public async Task FR_DESK_02_BR_02_Create_BorrowDateAndDueDateUseTheClockAfterTheLocks()
    {
        _repo.BeforeLockCopyIds = (_, _) => _clock.Now = T0.AddMinutes(5); // chờ khóa 5 phút

        var loan = (await Borrow(1, 1)).Value.Single();

        Assert.Equal(T0.AddMinutes(5), loan.BorrowDate);
        Assert.Equal(T0.AddMinutes(5).AddDays(14), loan.DueDate);
    }

    [Fact]
    public async Task FR_DESK_02_BR_13_BR_09_Create_MixedCart_ReservedCopyDoesNotDecrementStock_AvailableCopyDoes()
    {
        var reservation = await ConfirmedReservation(1, 20); // giữ bản 11: tồn sách 20 từ 2 → 1
        Assert.Equal(1, _repo.Books[20].AvailableCopies);

        var result = await Borrow(1, 1, reservation.BookCopyId); // bản 1 (Available) + bản 11 (đã giữ)

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);   // bản 1: −1
        Assert.Equal(1, _repo.Books[20].AvailableCopies);   // bản giữ: không đổi
        Assert.Null(result.Value[0].ReservationId);
        Assert.Equal(reservation.ReservationId, result.Value[1].ReservationId);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_13_Create_ReservedCopyAlsoCountsAgainstTheLimit()
    {
        var reservation = await ConfirmedReservation(1, 10);
        GiveOpenLoans(1, 5); // đã đủ hạn mức

        var result = await Borrow(1, reservation.BookCopyId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded); // đơn giữ không miễn hạn mức
        Assert.Equal(ReservationStatus.Confirmed, _repo.Reservations[reservation.ReservationId].Status);
    }

    [Fact]
    public async Task FR_DESK_02_BR_09_Create_AfterReservationCancelled_TheCopyIsBorrowedAsAnAvailableCopy()
    {
        var reservation = await ConfirmedReservation(1, 10);
        Assert.True((await _reservations.CancelAsync(1, reservation.ReservationId)).IsSuccess);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);

        var result = await Borrow(2, reservation.BookCopyId);

        var loan = Assert.Single(result.Value);
        Assert.Null(loan.ReservationId);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_RES_01_Reserve_AfterTheLastAvailableCopyIsBorrowed_IsUnavailable()
    {
        Assert.True((await Borrow(1, 21)).IsSuccess);

        var result = await _reservations.CreateAsync(2, 30);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.BookUnavailable);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    // ================= Giao dịch khác xen vào (mô phỏng, BR-38/BR-39) =================

    [Fact]
    public async Task FR_DESK_02_BR_38_Create_AnotherReaderBorrowedTheCopyBeforeWeLockedIt_Is409_WithoutTouchingTheOtherLoan()
    {
        _repo.BeforeLockCopyIds = (repo, _) =>
        {
            repo.BeforeLockCopyIds = null;
            repo.ExternalCommit(r =>
            {
                r.Copies[1].Status = CopyStatus.Borrowed; // quầy khác vừa cho độc giả 2 mượn bản 1
                r.Books[10].AvailableCopies--;
                r.Loans[900] = new LoanRecord
                {
                    LoanId = 900, Code = "TX-0900", ReaderId = 2, BookCopyId = 1, BookId = 10,
                    BorrowDate = T0, DueDate = T0.AddDays(14)
                };
            });
        };

        var result = await Borrow(1, 1, 2);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.CopyNotAvailable);
        Assert.Equal(CopyStatus.Available, _repo.Copies[2].Status);        // bản 2 của ta không bị đổi
        Assert.Equal(2, _repo.Books[10].AvailableCopies);                   // chỉ còn thay đổi của giao dịch kia
        var survivor = Assert.Single(_repo.Loans.Values);
        Assert.Equal(2, survivor.ReaderId);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_01_BR_38_Create_AnotherLoanOfTheSameReaderCommittedBeforeTheReaderLock_IsSeenByTheLimitCheck()
    {
        GiveOpenLoans(1, 4);
        _repo.BeforeLockReader = (repo, readerId) =>
        {
            repo.BeforeLockReader = null;
            repo.ExternalCommit(r => r.AddOpenLoan(readerId, T0, T0.AddDays(14))); // quầy khác vừa cho mượn cuốn thứ 5
        };

        var result = await Borrow(1, 1);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.LoanLimitExceeded);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(5, _repo.Loans.Count);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_09_BR_38_Create_ReservationCancelledByAnotherTransactionBeforeTheCopyLock_BorrowsAsAvailable()
    {
        var reservation = await ConfirmedReservation(1, 10);
        _repo.BeforeLockCopyIds = (repo, _) =>
        {
            repo.BeforeLockCopyIds = null;
            repo.ExternalCommit(r =>
            {
                r.Reservations[reservation.ReservationId].Status = ReservationStatus.Cancelled;
                r.Copies[reservation.BookCopyId].Status = CopyStatus.Available;
                r.Books[10].AvailableCopies++;
            });
        };

        var result = await Borrow(1, reservation.BookCopyId);

        var loan = Assert.Single(result.Value);
        Assert.Null(loan.ReservationId);                                     // quyết định theo trạng thái sau khi khóa
        Assert.Equal(ReservationStatus.Cancelled, _repo.Reservations[reservation.ReservationId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    [Fact]
    public async Task FR_DESK_02_BR_38_Create_SystemErrorMidway_RollsBackTheWholeCart_AndRethrows()
    {
        _repo.ThrowOnAddLoanAfter = 1; // phiếu đầu ghi được, phiếu thứ hai nổ

        await Assert.ThrowsAsync<InvalidOperationException>(() => Borrow(1, 1, 2));

        Assert.Empty(_repo.Loans);
        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);
        Assert.Equal(CopyStatus.Available, _repo.Copies[2].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Equal(1, _repo.Rollbacks);
        Assert.Equal(0, _repo.Commits);
        _repo.AssertLoansConsistent(maxBooks: 5);
    }

    // ================= Dữ liệu vào sai (endpoint phải chặn trước bằng 400) =================

    [Fact]
    public async Task FR_DESK_02_Create_EmptyCart_IsAnArgumentError()
        => await Assert.ThrowsAsync<ArgumentException>(() => _loans.CreateAsync(Code(1), []));

    [Fact]
    public async Task FR_DESK_02_Create_DuplicateCopyInCart_IsAnArgumentError()
        => await Assert.ThrowsAsync<ArgumentException>(() => _loans.CreateAsync(Code(1), [1, 2, 1]));

    [Fact]
    public async Task FR_DESK_02_Create_BlankUserCode_IsAnArgumentError()
        => await Assert.ThrowsAsync<ArgumentException>(() => _loans.CreateAsync("", [1]));

    // ================= Mô phỏng ngẫu nhiên: bất biến tồn kho, hạn mức, đơn giữ =================

    [Theory]
    [InlineData(11)]
    [InlineData(23)]
    [InlineData(37)]
    [InlineData(59)]
    public async Task AC_04_BR_01_BR_09_BR_13_BR_38_RandomMixOfReserveConfirmCancelBorrowReturn_KeepsEveryInvariant(int seed)
    {
        var random = new Random(seed);
        var readers = new[] { 1, 2, 3, 4 };
        _repo.AddReader(3);
        _repo.AddReader(4);
        var books = new[] { 10, 20, 30, 40 };
        var maxBooks = BusinessParameters.Default.MaxBooks;

        for (var step = 0; step < 300; step++)
        {
            var reader = readers[random.Next(readers.Length)];
            switch (random.Next(8))
            {
                case 0:
                    await _reservations.CreateAsync(reader, books[random.Next(books.Length)]);
                    break;
                case 1:
                    if (await PickReservation(random, ReservationStatus.Pending) is { } pending)
                        await _reservations.ConfirmAsync(pending.ReservationId, 900);
                    break;
                case 2:
                    if (await PickReservation(random, null) is { } open)
                        await _reservations.CancelAsync(open.ReaderId, open.ReservationId);
                    break;
                case 3:
                    if (await PickReservation(random, ReservationStatus.Pending) is { } toReject)
                        await _reservations.RejectAsync(toReject.ReservationId, 900);
                    break;
                case 4:
                case 5:
                    var cart = _repo.Copies.Keys.OrderBy(_ => random.Next()).Take(random.Next(1, 4)).ToArray();
                    await Borrow(reader, cart);
                    break;
                case 6: // trả sách (làm bởi BE-303 sau này): mô phỏng trả Good để giữ vòng đời trọn vẹn
                    if (_repo.Loans.Values.Where(l => l.Status != LoanStatus.Returned).OrderBy(_ => random.Next()).FirstOrDefault() is { } loan)
                    {
                        loan.Status = LoanStatus.Returned;
                        loan.ReturnDate = _clock.GetUtcNow();
                        loan.ReturnCondition = ReturnCondition.Good;
                        _repo.Copies[loan.BookCopyId].Status = CopyStatus.Available;
                        _repo.Books[loan.BookId].AvailableCopies++;
                    }
                    break;
                default:
                    _clock.Now = _clock.Now.AddHours(random.Next(1, 40));
                    await _reservations.ExpireDueAsync();
                    break;
            }

            _repo.AssertLoansConsistent(maxBooks);
        }

        Assert.NotEmpty(_repo.Loans); // mô phỏng thật sự đã cho mượn
    }

    private Task<ReservationRecord?> PickReservation(Random random, ReservationStatus? status)
    {
        var open = _repo.Reservations.Values
            .Where(r => ReservationStateMachine.IsOpen(r.Status) && (status is null || r.Status == status))
            .OrderBy(r => r.ReservationId).ToList();
        return Task.FromResult(open.Count == 0 ? null : open[random.Next(open.Count)]);
    }
}
