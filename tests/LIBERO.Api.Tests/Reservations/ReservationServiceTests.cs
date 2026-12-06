using System.Globalization;
using System.Text.Json;
using LIBERO.Api.Auditing;
using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Api.Reservations;
using LIBERO.Api.Tests.Infrastructure;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Notifications;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Reservations;

/// <summary>
/// BE-301 (phần logic): đặt giữ, hủy, xác nhận, từ chối, hết hạn trên repository giả (không DB).
/// Test đồng thời trên PostgreSQL thật là việc của BE-311.
/// </summary>
public class ReservationServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 2, 0, 0, TimeSpan.Zero);

    private readonly InMemoryReservationRepository _repo = new();
    private readonly FixedParametersProvider _parameters = new(BusinessParameters.Default);
    private readonly FakeTimeProvider _clock = new(T0);
    private readonly ReservationService _service;

    public ReservationServiceTests()
    {
        _service = new ReservationService(_repo, _parameters, _clock);
        _repo.AddReader(1);
        _repo.AddReader(2);
        _repo.AddBook(10, copyCount: 3); // bản sao 1, 2, 3
    }

    private async Task<ReservationRecord> Create(int reader = 1, int book = 10)
        => (await _service.CreateAsync(reader, book)).Value;

    private static void AssertViolation(Result r, ViolationKind kind, string? code)
    {
        Assert.False(r.IsSuccess);
        Assert.Equal(kind, r.Violation!.Kind);
        Assert.Equal(code, r.Violation.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Violation.Message));
    }

    // ================= Đặt giữ: đường thành công =================

    [Fact]
    public async Task FR_RES_01_BR_04_BR_09_BR_15_Create_ReservesLowestAvailableCopy_DecrementsStock_Pending()
    {
        var result = await _service.CreateAsync(1, 10);

        Assert.True(result.IsSuccess);
        var r = result.Value;
        Assert.Equal(ReservationStatus.Pending, r.Status);
        Assert.Equal(1, r.ReaderId);
        Assert.Equal(10, r.BookId);
        Assert.Equal(1, r.BookCopyId);                       // bản sao có BookCopyId nhỏ nhất
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[1].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);    // BR-09: -1
        Assert.Equal(3, _repo.Books[10].TotalCopies);
        Assert.Equal(T0, r.ReservedAt);
        Assert.Equal(T0.AddHours(72), r.ExpiresAt);          // BR-04
        Assert.Contains(r.ReservationId, _repo.Reservations.Keys);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task FR_RES_01_Create_GeneratesSequentialCodes_RS_xxxx()
    {
        var first = await Create(1);
        var second = await Create(2);

        Assert.Equal("RS-0001", first.Code);
        Assert.Equal("RS-0002", second.Code);
    }

    [Fact]
    public async Task BR_04_BR_35_Create_UsesConfiguredReserveHours_AndIsNotRetroactive()
    {
        var first = await Create(1);
        _parameters.Current = BusinessParameters.Default with { ReserveHours = 24 };

        var second = await Create(2);

        Assert.Equal(T0.AddHours(72), first.ExpiresAt);   // đơn cũ giữ nguyên hạn
        Assert.Equal(T0.AddHours(24), second.ExpiresAt);  // đơn mới theo cấu hình mới
    }

    [Fact]
    public async Task BR_39_D_05_Create_SkipsBorrowedAndDamagedCopies_PicksLowestUsable()
    {
        _repo.Copies[1].Status = CopyStatus.Borrowed;
        _repo.Copies[2].Condition = CopyCondition.Damaged;
        _repo.Books[10].AvailableCopies = 2;

        var r = await Create();

        Assert.Equal(3, r.BookCopyId);
    }

    [Fact]
    public async Task D_05_Create_AcceptsMinorDamageCopy()
    {
        _repo.Copies[1].Condition = CopyCondition.MinorDamage;

        var r = await Create();

        Assert.Equal(1, r.BookCopyId);
    }

    [Fact]
    public async Task BR_38_BR_39_Create_LocksCopiesFirstInAscendingIdOrder_ThenBook()
    {
        await Create();

        Assert.Equal(["copies:1,2,3", "book:10"], _repo.LockLog);
    }

    [Fact]
    public async Task BR_38_Create_RunsInOneTransaction_CommittedOnSuccess()
    {
        await Create();

        Assert.Equal(1, _repo.Commits);
        Assert.Equal(0, _repo.Rollbacks);
    }

    // ================= Đặt giữ: điều kiện BR-15 =================

    [Fact]
    public async Task BR_29_BR_15_Create_LockedAccount_Forbidden_AccountLocked_NoChange()
    {
        _repo.AddReader(3, UserStatus.Locked);

        var result = await _service.CreateAsync(3, 10);

        AssertViolation(result, ViolationKind.Forbidden, ApiErrorCodes.AccountLocked); // #21: 403
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Empty(_repo.Reservations);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_05_BR_15_Create_UnpaidFines_Conflict_ReaderHasUnpaidFines()
    {
        _repo.AddReader(3, fines: 5000m);

        var result = await _service.CreateAsync(3, 10);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReaderHasUnpaidFines);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_15_Create_LockedIsCheckedBeforeFines()
    {
        _repo.AddReader(3, UserStatus.Locked, fines: 5000m);

        AssertViolation(await _service.CreateAsync(3, 10), ViolationKind.Forbidden, ApiErrorCodes.AccountLocked);
    }

    [Fact]
    public async Task BR_43_Create_UnknownReader_NotFound()
    {
        AssertViolation(await _service.CreateAsync(99, 10), ViolationKind.NotFound, null);
    }

    [Fact]
    public async Task BR_43_Create_UnknownBook_NotFound()
    {
        AssertViolation(await _service.CreateAsync(1, 999), ViolationKind.NotFound, null);
    }

    [Fact]
    public async Task BR_21_Create_InactiveBook_NotFound_NoNewTransactionOnDeactivatedTitle()
    {
        _repo.Books[10].IsActive = false;

        AssertViolation(await _service.CreateAsync(1, 10), ViolationKind.NotFound, null);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
    }

    [Theory]
    [InlineData(ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Confirmed)]
    public async Task BR_15_AC_10_Create_DuplicateOpenReservation_DuplicateReservation_409(ReservationStatus open)
    {
        var first = await Create();
        first.Status = open;

        var second = await _service.CreateAsync(1, 10);

        AssertViolation(second, ViolationKind.Conflict, ApiErrorCodes.DuplicateReservation);
        Assert.Equal(2, _repo.Books[10].AvailableCopies); // lần thứ hai không trừ thêm
        _repo.AssertConsistent();
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.Completed)]
    public async Task BR_15_Create_AfterPreviousReservationClosed_IsAllowedAgain(ReservationStatus closed)
    {
        var first = await Create();
        if (closed == ReservationStatus.Completed)
        {
            // Mượn từ đơn: bản sao Reserved → Borrowed, đơn Completed (không nhả bản sao).
            _repo.Copies[first.BookCopyId].Status = CopyStatus.Borrowed;
        }
        else
        {
            _repo.Copies[first.BookCopyId].Status = CopyStatus.Available;
            _repo.Books[10].AvailableCopies++;
        }
        first.Status = closed;

        var again = await _service.CreateAsync(1, 10);

        Assert.True(again.IsSuccess);
    }

    [Fact]
    public async Task BR_15_Create_DifferentReadersCanReserveSameTitle()
    {
        await Create(1);
        var second = await _service.CreateAsync(2, 10);

        Assert.True(second.IsSuccess);
        Assert.Equal(1, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_15_Create_DuplicateIsReportedBeforeOutOfStock_WhenReaderHoldsTheLastCopy()
    {
        _repo.AddBook(20, copyCount: 1, firstCopyId: 100);
        await Create(1, 20);

        var again = await _service.CreateAsync(1, 20);

        AssertViolation(again, ViolationKind.Conflict, ApiErrorCodes.DuplicateReservation);
    }

    [Fact]
    public async Task BR_15_Create_NoAvailableCopy_BookUnavailable_409()
    {
        _repo.AddBook(20, copyCount: 1, firstCopyId: 100);
        await Create(1, 20);

        var result = await _service.CreateAsync(2, 20);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.BookUnavailable);
        Assert.Equal(0, _repo.Books[20].AvailableCopies);
        _repo.AssertConsistent();
    }

    // ================= Tồn kho không âm, tranh chấp bản cuối =================

    [Fact]
    public async Task AC_04_AC_05_BR_09_BR_40_MoreReadersThanCopies_ExactlyCopyCountSucceed_StockNeverNegative()
    {
        for (var id = 11; id <= 15; id++) _repo.AddReader(id);

        var results = new List<Result<ReservationRecord>>();
        for (var id = 11; id <= 15; id++) results.Add(await _service.CreateAsync(id, 10));

        Assert.Equal(3, results.Count(r => r.IsSuccess));
        Assert.All(results.Where(r => !r.IsSuccess), r => Assert.Equal(ApiErrorCodes.BookUnavailable, r.Violation!.Code));
        Assert.Equal(0, _repo.Books[10].AvailableCopies);
        Assert.Equal(3, _repo.Reservations.Values.Select(r => r.BookCopyId).Distinct().Count());
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_39_AC_05_LastCopyTakenByAnotherTransactionBetweenReadAndLock_ConcurrencyConflict_WithSrsMessage()
    {
        _repo.AddBook(20, copyCount: 1, firstCopyId: 100);
        // Người thứ nhất đã đọc thấy "còn 1 bản" nhưng chưa khóa kịp; người khác commit giữ bản đó.
        _repo.BeforeLockCopies = (repo, bookId) =>
        {
            repo.BeforeLockCopies = null;
            repo.ExternalCommit(r =>
            {
                r.Copies[100].Status = CopyStatus.Reserved;
                r.Books[bookId].AvailableCopies = 0;
                r.Reservations[900] = new ReservationRecord
                {
                    ReservationId = 900, Code = "RS-0900", ReaderId = 2, BookId = bookId, BookCopyId = 100,
                    Status = ReservationStatus.Pending, ReservedAt = T0, ExpiresAt = T0.AddHours(72)
                };
            });
        };

        var result = await _service.CreateAsync(1, 20);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ConcurrencyConflict);
        Assert.Equal("Rất tiếc, cuốn sách này vừa được người khác đặt giữ trước bạn ít giây. Vui lòng chọn sách khác",
            result.Violation!.Message);
        Assert.DoesNotContain(_repo.Reservations.Values, r => r.ReaderId == 1);   // người đến sau không có đơn
        Assert.Equal(0, _repo.Books[20].AvailableCopies);                         // không âm
        _repo.AssertConsistent();
    }

    // ================= Atomicity (BR-38) =================

    [Fact]
    public async Task BR_38_Create_SystemErrorMidway_RollsBackCopyAndStock()
    {
        _repo.ThrowOnAddReservation = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(1, 10));

        Assert.Equal(CopyStatus.Available, _repo.Copies[1].Status);   // đã đổi sang Reserved rồi bị hoàn lại
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.Empty(_repo.Reservations);
        Assert.Equal(1, _repo.Rollbacks);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_38_Create_RuleViolation_RollsBack_NothingPersisted()
    {
        _repo.AddReader(3, fines: 1000m);

        await _service.CreateAsync(3, 10);

        Assert.Equal(1, _repo.Rollbacks);
        Assert.Equal(0, _repo.Commits);
    }

    // ================= Hủy (độc giả) =================

    [Fact]
    public async Task FR_RES_04_BR_04_BR_09_Cancel_ByOwner_Pending_ReleasesCopy_StockPlusOne()
    {
        var r = await Create();
        _clock.Now = T0.AddHours(1);

        var result = await _service.CancelAsync(1, r.ReservationId);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Cancelled, result.Value.Status);
        Assert.Equal(T0.AddHours(1), result.Value.ProcessedAt);
        Assert.Equal(CopyStatus.Available, _repo.Copies[r.BookCopyId].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task FR_RES_04_BR_04_Cancel_ByOwner_Confirmed_IsAllowed()
    {
        var r = await Create();
        await _service.ConfirmAsync(r.ReservationId, 900);

        var result = await _service.CancelAsync(1, r.ReservationId);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_32_BR_42_Cancel_AnotherReadersReservation_Forbidden_NoChange()
    {
        var r = await Create(1);

        var result = await _service.CancelAsync(2, r.ReservationId);

        AssertViolation(result, ViolationKind.Forbidden, null);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r.BookCopyId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_43_Cancel_UnknownReservation_NotFound()
    {
        AssertViolation(await _service.CancelAsync(1, 999), ViolationKind.NotFound, null);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Expired)]
    public async Task BR_44_Cancel_FinalStatus_ReservationNotActionable_StockUnchanged(ReservationStatus final)
    {
        var r = await Create();
        _repo.Reservations[r.ReservationId].Status = final; // trạng thái cuối do thao tác khác tạo ra
        var stockBefore = _repo.Books[10].AvailableCopies;

        var result = await _service.CancelAsync(1, r.ReservationId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(stockBefore, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_04_Cancel_AfterExpiry_NotActionable_EvenIfJobHasNotRunYet()
    {
        var r = await Create();
        _clock.Now = r.ExpiresAt.AddSeconds(1);

        var result = await _service.CancelAsync(1, r.ReservationId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r.BookCopyId].Status);
    }

    [Fact]
    public async Task BR_04_BR_15_Create_SameBookAfterOverdueReservation_JobNotRunYet_ExpiresOldOneAndSucceeds()
    {
        // Review: đơn quá hạn mà job chưa chạy vẫn chặn đặt lại (DUPLICATE_RESERVATION) dù độc giả không còn giữ được sách.
        var old = await Create();
        _clock.Now = old.ExpiresAt.AddMinutes(1);

        var result = await _service.CreateAsync(1, 10);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[old.ReservationId].Status);
        Assert.Equal(ReservationStatus.Pending, result.Value.Status);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_BR_09_Create_LastCopyHeldByOverdueReservation_JobNotRunYet_CopyIsReleasedAndReusable()
    {
        var single = 20;
        _repo.AddBook(single, copyCount: 1, firstCopyId: 100);
        var old = (await _service.CreateAsync(2, single)).Value;
        _clock.Now = old.ExpiresAt.AddSeconds(1);

        var result = await _service.CreateAsync(1, single);

        Assert.True(result.IsSuccess);
        Assert.Equal(old.BookCopyId, result.Value.BookCopyId);
        Assert.Equal(0, _repo.Books[single].AvailableCopies); // tồn không âm, không đếm đôi
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_Create_ExactlyAtExpiresAt_OldReservationStillOpen_StillDuplicate()
    {
        var old = await Create();
        _clock.Now = old.ExpiresAt; // đúng ExpiresAt vẫn còn hiệu lực (cùng biên với Cancel)

        AssertViolation(await _service.CreateAsync(1, 10), ViolationKind.Conflict, ApiErrorCodes.DuplicateReservation);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[old.ReservationId].Status);
    }

    [Fact]
    public async Task FR_RES_06_BR_04_ExpireOverdueBeforeRead_ExpiresOverdue_LeavesFutureOnes_AndReleasesCopy()
    {
        var overdue = await Create(reader: 1);
        _clock.Now = overdue.ExpiresAt.AddMinutes(1);
        var fresh = await Create(reader: 2); // đặt sau thời điểm đơn đầu quá hạn nên hạn còn xa

        await _service.ExpireOverdueBeforeReadAsync();

        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[overdue.ReservationId].Status);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[fresh.ReservationId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies); // 3 bản − 1 đơn còn hiệu lực; bản của đơn quá hạn đã được nhả (BR-09)
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_Cancel_ExactlyAtExpiresAt_StillAllowed_72HoursIsTheMaximum()
    {
        var r = await Create();
        _clock.Now = r.ExpiresAt;

        Assert.True((await _service.CancelAsync(1, r.ReservationId)).IsSuccess);
    }

    [Fact]
    public async Task BR_09_Cancel_ThenSameReaderCanReserveAgain_ReusingTheReleasedCopy()
    {
        var r = await Create();
        await _service.CancelAsync(1, r.ReservationId);

        var again = await _service.CreateAsync(1, 10);

        Assert.True(again.IsSuccess);
        Assert.Equal(1, again.Value.BookCopyId);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_38_BR_39_Cancel_CopyAlreadyChangedByAnotherTransaction_ConcurrencyConflict_RolledBack()
    {
        var r = await Create();
        _repo.Copies[r.BookCopyId].Status = CopyStatus.Borrowed; // giao dịch khác đã cho mượn bản này

        var result = await _service.CancelAsync(1, r.ReservationId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ConcurrencyConflict);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_38_Cancel_LocksCopyBeforeBook()
    {
        var r = await Create();
        _repo.LockLog.Clear();

        await _service.CancelAsync(1, r.ReservationId);

        // Thứ tự khóa chung: bản sao → đơn → đầu sách.
        Assert.Equal([$"copy:{r.BookCopyId}", $"reservation:{r.ReservationId}", "book:10"], _repo.LockLog);
    }

    // ================= Thủ thư xác nhận / từ chối =================

    [Fact]
    public async Task FR_RES_03_BR_14_Confirm_Pending_BecomesConfirmed_CopyStaysReserved_StockUnchanged()
    {
        var r = await Create();

        var result = await _service.ConfirmAsync(r.ReservationId, 900);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Confirmed, result.Value.Status);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r.BookCopyId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task FR_RES_03_BR_14_Confirm_Twice_SecondIsNotActionable()
    {
        var r = await Create();
        await _service.ConfirmAsync(r.ReservationId, 900);

        AssertViolation(await _service.ConfirmAsync(r.ReservationId, 900), ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
    }

    [Fact]
    public async Task FR_RES_03_BR_14_Confirm_CancelledReservation_NotActionable()
    {
        var r = await Create();
        await _service.CancelAsync(1, r.ReservationId);

        AssertViolation(await _service.ConfirmAsync(r.ReservationId, 900), ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
    }

    [Fact]
    public async Task FR_RES_03_BR_14_Confirm_ExpiredPending_NotActionable()
    {
        var r = await Create();
        _clock.Now = r.ExpiresAt.AddMinutes(1);

        AssertViolation(await _service.ConfirmAsync(r.ReservationId, 900), ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
    }

    [Fact]
    public async Task FR_RES_03_BR_43_ConfirmAndReject_UnknownReservation_NotFound()
    {
        AssertViolation(await _service.ConfirmAsync(999, 900), ViolationKind.NotFound, null);
        AssertViolation(await _service.RejectAsync(999, 900), ViolationKind.NotFound, null);
    }

    [Fact]
    public async Task FR_RES_03_BR_09_BR_14_Reject_Pending_ReleasesCopy_StockPlusOne()
    {
        var r = await Create();

        var result = await _service.RejectAsync(r.ReservationId, 900);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Rejected, result.Value.Status);
        Assert.NotNull(result.Value.ProcessedAt);
        Assert.Equal(CopyStatus.Available, _repo.Copies[r.BookCopyId].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_14_Reject_Confirmed_NotActionable_OnlyPendingCanBeRejected()
    {
        var r = await Create();
        await _service.ConfirmAsync(r.ReservationId, 900);

        var result = await _service.RejectAsync(r.ReservationId, 900);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r.BookCopyId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_14_Reject_ThenReaderMayReserveAgain()
    {
        var r = await Create();
        await _service.RejectAsync(r.ReservationId, 900);

        Assert.True((await _service.CreateAsync(1, 10)).IsSuccess);
    }

    // ================= Hết hạn giữ (job) =================

    [Fact]
    public async Task FR_RES_06_BR_04_BR_09_ExpireDue_ExpiresPendingAndConfirmed_ReleasesCopies()
    {
        var pending = await Create(1);
        var confirmed = await Create(2);
        await _service.ConfirmAsync(confirmed.ReservationId, 900);
        _clock.Now = T0.AddHours(72).AddMinutes(1);

        var result = await _service.ExpireDueAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);
        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[pending.ReservationId].Status);
        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[confirmed.ReservationId].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        Assert.All(_repo.Copies.Values, c => Assert.Equal(CopyStatus.Available, c.Status));
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_ExpireDue_ExactlyAtExpiresAt_NotExpiredYet()
    {
        var r = await Create();
        _clock.Now = r.ExpiresAt;

        var result = await _service.ExpireDueAsync();

        Assert.Equal(0, result.Value);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status);
    }

    [Fact]
    public async Task BR_04_ExpireDue_IsIdempotent_SecondRunExpiresNothing_StockNotDoubleCounted()
    {
        await Create();
        _clock.Now = T0.AddHours(100);

        var first = await _service.ExpireDueAsync();
        var second = await _service.ExpireDueAsync();

        Assert.Equal(1, first.Value);
        Assert.Equal(0, second.Value);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_ExpireDue_IgnoresFinalStatuses()
    {
        var r = await Create();
        await _service.CancelAsync(1, r.ReservationId);
        _clock.Now = T0.AddHours(200);

        var result = await _service.ExpireDueAsync();

        Assert.Equal(0, result.Value);
        Assert.Equal(ReservationStatus.Cancelled, _repo.Reservations[r.ReservationId].Status);
        Assert.Equal(3, _repo.Books[10].AvailableCopies);
    }

    [Fact]
    public async Task BR_04_BR_38_ExpireDue_InconsistentItem_IsSkipped_OtherItemsStillExpire()
    {
        var a = await Create(1);
        var b = await Create(2);
        _clock.Now = T0.AddHours(100);
        _repo.Copies[b.BookCopyId].Status = CopyStatus.Borrowed; // bản của đơn b bị đổi trạng thái ngoài luồng

        var result = await _service.ExpireDueAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[a.ReservationId].Status);
        Assert.Equal(CopyStatus.Available, _repo.Copies[a.BookCopyId].Status);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[b.ReservationId].Status); // đơn lỗi giữ nguyên
        Assert.Equal(CopyStatus.Borrowed, _repo.Copies[b.BookCopyId].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies); // 3 − 2 đơn + 1 bản của đơn a
    }

    [Fact]
    public async Task BR_04_ExpireDue_OnlyInconsistentItemsLeft_StopsInsteadOfLooping()
    {
        var a = await Create(1);
        _clock.Now = T0.AddHours(100);
        _repo.Copies[a.BookCopyId].Status = CopyStatus.Borrowed;

        var result = await _service.ExpireDueAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
    }

    [Fact]
    public async Task BR_04_ExpireDue_MoreThanOneBatch_ExpiresEverything_InSeparateTransactions()
    {
        var total = ReservationService.ExpireBatchSize * 2 + 5;
        _repo.AddBook(30, copyCount: total, firstCopyId: 1000);
        for (var reader = 100; reader < 100 + total; reader++)
        {
            _repo.AddReader(reader);
            Assert.True((await _service.CreateAsync(reader, 30)).IsSuccess);
        }
        _clock.Now = T0.AddHours(100);
        var commitsBefore = _repo.Commits;

        var result = await _service.ExpireDueAsync();

        Assert.Equal(total, result.Value);
        Assert.Equal(total, _repo.Books[30].AvailableCopies);
        Assert.Equal(3, _repo.Commits - commitsBefore); // 100 + 100 + 5
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_32_BR_38_Confirm_ReservationCancelledWhileWaitingForLock_NotActionable()
    {
        var r = await Create();
        _repo.BeforeLockReservation = (repo, id) =>
        {
            repo.BeforeLockReservation = null;
            repo.ExternalCommit(x =>
            {
                x.Reservations[id].Status = ReservationStatus.Cancelled;
                x.Copies[r.BookCopyId].Status = CopyStatus.Available;
                x.Books[10].AvailableCopies = 3;
            });
        };

        var result = await _service.ConfirmAsync(r.ReservationId, 900);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(ReservationStatus.Cancelled, _repo.Reservations[r.ReservationId].Status); // không bị ghi đè thành Confirmed
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_ExpireDue_MoreThanOneBatchOfInconsistentItems_DoesNotStarveValidExpiredOnes()
    {
        // Review M2: 100 đơn lỗi đứng đầu hàng đợi (bản sao không còn Reserved) làm lô đầu không hết hạn được đơn nào.
        // Trước đây job dừng ngay ở lô đó nên đơn hợp lệ thứ 101 không bao giờ được xử lý.
        var total = ReservationService.ExpireBatchSize + 1;
        _repo.AddBook(30, copyCount: total, firstCopyId: 1000);
        var created = new List<ReservationRecord>();
        for (var reader = 100; reader < 100 + total; reader++)
        {
            _repo.AddReader(reader);
            created.Add((await _service.CreateAsync(reader, 30)).Value);
        }
        foreach (var broken in created.Take(ReservationService.ExpireBatchSize))
            _repo.Copies[broken.BookCopyId].Status = CopyStatus.Borrowed;
        _clock.Now = T0.AddHours(100);

        var result = await _service.ExpireDueAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);
        var last = created[^1];
        Assert.Equal(ReservationStatus.Expired, _repo.Reservations[last.ReservationId].Status);
        Assert.Equal(CopyStatus.Available, _repo.Copies[last.BookCopyId].Status);
        Assert.All(created.Take(ReservationService.ExpireBatchSize),
            r => Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status)); // đơn lỗi giữ nguyên
    }

    [Fact]
    public async Task BR_04_BR_38_Cancel_ClockIsReadAfterTheLocks_ReservationThatExpiredWhileWaiting_IsRejected()
    {
        // Review L1: chờ khóa lâu, trong lúc chờ đơn quá hạn giữ. Kiểm tra hạn phải dùng thời điểm sau khi có khóa.
        var r = await Create();
        _repo.BeforeLockReservation = (_, _) => _clock.Now = r.ExpiresAt.AddSeconds(1);

        var result = await _service.CancelAsync(1, r.ReservationId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[r.ReservationId].Status);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BR_04_BR_38_Create_ReservedAtAndExpiryUseTheTimeAfterTheLocks()
    {
        _repo.BeforeLockCopies = (_, _) => _clock.Now = T0.AddMinutes(10); // chờ khóa 10 phút

        var r = (await _service.CreateAsync(1, 10)).Value;

        Assert.Equal(T0.AddMinutes(10), r.ReservedAt);
        Assert.Equal(T0.AddMinutes(10).AddHours(72), r.ExpiresAt); // BR-04: hạn tính từ lúc thật sự giữ được bản sao
    }

    [Fact]
    public async Task BR_38_ExpireDue_LocksCopiesInAscendingBookCopyIdOrder()
    {
        var a = await Create(1); // bản 1
        var b = await Create(2); // bản 2
        _clock.Now = T0.AddHours(100);
        _repo.LockLog.Clear();

        await _service.ExpireDueAsync();

        var copyLocks = _repo.LockLog.Where(l => l.StartsWith("copy:")).ToList();
        Assert.Equal([$"copy:{a.BookCopyId}", $"copy:{b.BookCopyId}"], copyLocks);
    }

    [Fact]
    public async Task BR_38_ExpireDue_LocksEveryCopyBeforeAnyBook()
    {
        await Create(1); // bản 1
        await Create(2); // bản 2, cùng đầu sách 10
        _clock.Now = T0.AddHours(100);
        _repo.LockLog.Clear();

        await _service.ExpireDueAsync();

        var lastCopy = _repo.LockLog.FindLastIndex(l => l.StartsWith("copy:"));
        var firstBook = _repo.LockLog.FindIndex(l => l.StartsWith("book:"));
        Assert.True(lastCopy >= 0 && firstBook >= 0);
        Assert.True(lastCopy < firstBook, $"Khóa bản sao phải xong trước khi khóa đầu sách: {string.Join(" → ", _repo.LockLog)}");
    }

    // ===== Đơn bị giao dịch khác đổi trong lúc chờ khóa (ABA): bản sao đã được người khác giữ lại =====

    /// <summary>
    /// Sau khi service đọc đơn r1 và trước khi khóa bản sao: r1 bị hủy, rồi đọc giả 2 giữ đúng bản sao đó (đơn 901).
    /// </summary>
    private void SimulateCancelThenRebook(ReservationRecord r1)
        => _repo.BeforeLockCopy = (repo, copyId) =>
        {
            repo.BeforeLockCopy = null;
            repo.ExternalCommit(x =>
            {
                x.Reservations[r1.ReservationId].Status = ReservationStatus.Cancelled;
                x.Copies[copyId].Status = CopyStatus.Reserved; // Reserved → Available (+1) → Reserved (-1): tồn không đổi
                x.Reservations[901] = new ReservationRecord
                {
                    ReservationId = 901, Code = "RS-0901", ReaderId = 2, BookId = 10, BookCopyId = copyId,
                    Status = ReservationStatus.Pending, ReservedAt = _clock.Now, ExpiresAt = _clock.Now.AddHours(72)
                };
            });
        };

    [Fact]
    public async Task AC_04_BR_09_BR_38_Cancel_ReservationChangedWhileWaitingForLock_NotActionable_OtherReadersCopyUntouched()
    {
        var r1 = await Create(1);
        SimulateCancelThenRebook(r1);

        var result = await _service.CancelAsync(1, r1.ReservationId);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.ReservationNotActionable);
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r1.BookCopyId].Status); // vẫn thuộc đơn 901
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[901].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task AC_04_BR_09_BR_38_ExpireDue_ReservationChangedWhileWaitingForLock_Skipped_OtherReadersCopyUntouched()
    {
        var r1 = await Create(1);
        _clock.Now = T0.AddHours(100);
        SimulateCancelThenRebook(r1);

        var result = await _service.ExpireDueAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(ReservationStatus.Cancelled, _repo.Reservations[r1.ReservationId].Status); // không bị ghi đè thành Expired
        Assert.Equal(CopyStatus.Reserved, _repo.Copies[r1.BookCopyId].Status);
        Assert.Equal(ReservationStatus.Pending, _repo.Reservations[901].Status);
        Assert.Equal(2, _repo.Books[10].AvailableCopies);
        _repo.AssertConsistent();
    }

    // ================= AC-04: tồn kho nhất quán qua chuỗi thao tác ngẫu nhiên =================

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2026)]
    public async Task AC_04_BR_09_BR_40_RandomOperationSequence_KeepsInventoryConsistent(int seed)
    {
        var rng = new Random(seed);
        for (var id = 3; id <= 8; id++) _repo.AddReader(id);
        _repo.AddBook(11, copyCount: 2, firstCopyId: 20);
        var books = new[] { 10, 11 };

        for (var step = 0; step < 400; step++)
        {
            switch (rng.Next(6))
            {
                case 0 or 1:
                    await _service.CreateAsync(rng.Next(1, 9), books[rng.Next(books.Length)]);
                    break;
                case 2 when _repo.Reservations.Count > 0:
                    var cancel = _repo.Reservations.Values.ElementAt(rng.Next(_repo.Reservations.Count));
                    await _service.CancelAsync(rng.Next(1, 9), cancel.ReservationId);
                    break;
                case 3 when _repo.Reservations.Count > 0:
                    await _service.ConfirmAsync(_repo.Reservations.Values.ElementAt(rng.Next(_repo.Reservations.Count)).ReservationId, 900);
                    break;
                case 4 when _repo.Reservations.Count > 0:
                    await _service.RejectAsync(_repo.Reservations.Values.ElementAt(rng.Next(_repo.Reservations.Count)).ReservationId, 900);
                    break;
                case 5:
                    _clock.Now = _clock.Now.AddHours(rng.Next(0, 40));
                    await _service.ExpireDueAsync();
                    break;
            }

            _repo.AssertConsistent();
        }
    }

    // ================= BE-301: tích hợp IEmailSender và INotificationService =================

    private sealed class SpyEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default)
        {
            Sent.Add(message);
            return Task.FromResult(true);
        }
    }

    private sealed class SpyNotificationService : INotificationService
    {
        public List<(int UserId, NotificationContent Content)> UserNotifications { get; } = [];
        public List<(UserRole Role, NotificationContent Content)> RoleNotifications { get; } = [];

        public void Add(int userId, NotificationContent content) => UserNotifications.Add((userId, content));

        public Task<int> AddForRoleAsync(UserRole role, NotificationContent content, CancellationToken ct = default)
        {
            RoleNotifications.Add((role, content));
            return Task.FromResult(1);
        }
    }

    [Fact]
    public async Task BE_301_BR_11_BR_25_Create_QueuesConfirmationEmailAndNotifiesLibrarians_OnSuccessOnly()
    {
        var emails = new SpyEmailSender();
        var notifications = new SpyNotificationService();
        var service = new ReservationService(_repo, _parameters, _clock, emailSender: emails, notifications: notifications);

        var ok = await service.CreateAsync(1, 10);

        Assert.True(ok.IsSuccess);
        var mail = Assert.Single(emails.Sent);
        Assert.Equal("reader1@test.local", mail.To);
        Assert.Contains(ok.Value.Code, mail.Subject);
        Assert.Contains(ok.Value.Code, mail.Body);
        Assert.Contains(_repo.Copies[ok.Value.BookCopyId].Barcode, mail.Body);
        Assert.Equal($"reservation-created:{ok.Value.Code}", mail.DedupeKey);

        var (role, notif) = Assert.Single(notifications.RoleNotifications);
        Assert.Equal(UserRole.Librarian, role);
        Assert.Equal(NotificationTargets.Desk, notif.TargetScreen);
        Assert.Equal(NotificationTargets.DeskReservations, notif.TargetTab);
        Assert.Equal(ok.Value.Code, notif.TargetRefId);

        // Thất bại (trùng đơn) không được xếp email hoặc tạo thông báo mới
        var dup = await service.CreateAsync(1, 10);
        Assert.False(dup.IsSuccess);
        Assert.Single(emails.Sent);
        Assert.Single(notifications.RoleNotifications);
    }

    private sealed class ThrowingEmailSender : IEmailSender
    {
        public Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default)
            => throw new InvalidOperationException("SMTP outbox lỗi giả lập.");
    }

    [Theory]
    [InlineData("khong-phai-email")]
    [InlineData("Tên <a@b.com>")]
    [InlineData("")]
    public async Task BE_301_D_29_Create_InvalidOrMissingReaderEmail_StillSucceeds_WithoutQueuingEmail(string badEmail)
    {
        _repo.Readers[1] = new ReaderRecord
        {
            UserId = 1,
            UserCode = InMemoryReservationRepository.UserCodeOf(1),
            FullName = "Độc giả 1",
            Email = badEmail,
            Status = UserStatus.Active
        };
        var emails = new SpyEmailSender();
        var service = new ReservationService(_repo, _parameters, _clock, emailSender: emails);

        var result = await service.CreateAsync(1, 10);

        Assert.True(result.IsSuccess);
        Assert.Empty(emails.Sent);
        Assert.Equal(1, _repo.Commits);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BE_301_D_29_Create_OversizedReaderEmail_StillSucceeds_WithoutQueuingEmail()
    {
        var oversized = new string('a', 250) + "@test.com";
        _repo.Readers[1] = new ReaderRecord
        {
            UserId = 1,
            UserCode = InMemoryReservationRepository.UserCodeOf(1),
            FullName = "Độc giả 1",
            Email = oversized,
            Status = UserStatus.Active
        };
        var emails = new SpyEmailSender();
        var service = new ReservationService(_repo, _parameters, _clock, emailSender: emails);

        var result = await service.CreateAsync(1, 10);

        Assert.True(result.IsSuccess);
        Assert.Empty(emails.Sent);
    }

    [Fact]
    public async Task BE_301_D_29_Create_EmailQueueFailure_DoesNotRollbackReservation()
    {
        var service = new ReservationService(_repo, _parameters, _clock, emailSender: new ThrowingEmailSender());

        var result = await service.CreateAsync(1, 10);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _repo.Commits);
        Assert.Equal(0, _repo.Rollbacks);
        _repo.AssertConsistent();
    }

    [Fact]
    public async Task BE_301_BR_11_Create_ConfirmationEmailUsesInvariantDateFormat_RegardlessOfServerCulture()
    {
        var emails = new SpyEmailSender();
        var service = new ReservationService(_repo, _parameters, _clock, emailSender: emails);

        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var result = await service.CreateAsync(1, 10);
            Assert.True(result.IsSuccess);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        var expectedLocal = T0.AddHours(72).ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        var mail = Assert.Single(emails.Sent);
        Assert.Contains(expectedLocal, mail.Body);
        Assert.DoesNotContain(".", expectedLocal); // đảm bảo không dùng dấu chấm kiểu de-DE
    }

    [Fact]
    public async Task BE_301_BR_15_Create_ConcurrentSameReaderSingleCopyBook_ReturnsDuplicateReservation_NotConcurrencyConflict()
    {
        _repo.AddBook(11, copyCount: 1, firstCopyId: 50);
        _repo.BeforeLockCopies = (repo, bookId) =>
        {
            if (bookId != 11) return;
            repo.ExternalCommit(r =>
            {
                r.Copies[50].Status = CopyStatus.Reserved;
                r.Books[11].AvailableCopies = 0;
                r.Reservations[900] = new ReservationRecord
                {
                    ReservationId = 900,
                    Code = "RS-0900",
                    ReaderId = 1,
                    BookId = 11,
                    BookCopyId = 50,
                    Status = ReservationStatus.Pending,
                    ReservedAt = T0,
                    ExpiresAt = T0.AddHours(72)
                };
            });
        };

        var result = await _service.CreateAsync(1, 11);

        AssertViolation(result, ViolationKind.Conflict, ApiErrorCodes.DuplicateReservation);
        Assert.Equal(1, _repo.Rollbacks);
        _repo.AssertConsistent();
    }

    // ================= BE-301: thông báo & Audit cho Confirm/Reject =================

    private sealed class SpyAuditLogWriter : IAuditLogWriter
    {
        public List<AuditEntry> Entries { get; } = [];
        public void Add(AuditEntry entry) => Entries.Add(entry);
    }

    [Fact]
    public async Task BE_301_BR_14_BR_25_BR_36_ConfirmAndReject_NotifyReaderAndRecordAuditWithBeforeAfter_OnlyOnSuccess()
    {
        var notifications = new SpyNotificationService();
        var audit = new SpyAuditLogWriter();
        var service = new ReservationService(_repo, _parameters, _clock, notifications: notifications, auditLog: audit);

        var r1 = (await service.CreateAsync(1, 10)).Value;
        var r2 = (await service.CreateAsync(2, 10)).Value;

        var confirmed = await service.ConfirmAsync(r1.ReservationId, actorUserId: 77);
        Assert.True(confirmed.IsSuccess);
        Assert.Equal(77, confirmed.Value.ConfirmedBy);

        var (readerId1, n1) = Assert.Single(notifications.UserNotifications);
        Assert.Equal(1, readerId1);
        Assert.Equal(NotificationTargets.Reservations, n1.TargetScreen);
        Assert.Equal(r1.Code, n1.TargetRefId);

        var confirmAudit = Assert.Single(audit.Entries);
        Assert.Equal(AuditActions.ReservationConfirmed, confirmAudit.Action);
        Assert.Equal("Reservation", confirmAudit.EntityType);
        Assert.Equal(r1.Code, confirmAudit.EntityId);
        Assert.Equal(77, confirmAudit.ActorUserId);
        using (var doc = JsonDocument.Parse(JsonSerializer.Serialize(confirmAudit.Details)))
        {
            Assert.Equal("Pending", doc.RootElement.GetProperty("before").GetProperty("status").GetString());
            Assert.Equal("Confirmed", doc.RootElement.GetProperty("after").GetProperty("status").GetString());
            Assert.Equal(77, doc.RootElement.GetProperty("after").GetProperty("confirmedBy").GetInt32());
        }

        // Xác nhận lần hai thất bại → không thêm thông báo hay audit
        Assert.False((await service.ConfirmAsync(r1.ReservationId, actorUserId: 77)).IsSuccess);
        Assert.Single(notifications.UserNotifications);
        Assert.Single(audit.Entries);

        var rejected = await service.RejectAsync(r2.ReservationId, actorUserId: 78);
        Assert.True(rejected.IsSuccess);
        Assert.Equal(2, notifications.UserNotifications.Count);
        Assert.Equal(2, audit.Entries.Count);
        Assert.Equal(AuditActions.ReservationRejected, audit.Entries[1].Action);
        Assert.Equal(r2.Code, audit.Entries[1].EntityId);
        Assert.Equal(78, audit.Entries[1].ActorUserId);
    }
}
