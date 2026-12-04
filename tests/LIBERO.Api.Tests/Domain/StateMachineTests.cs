using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reservations;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: máy trạng thái bản sao, đơn đặt giữ, phiếu mượn (SRS 4.5, CONTRACT_MAPPING §5).</summary>
public class StateMachineTests
{
    // ================= Bản sao =================

    public static TheoryData<CopyStatus, CopyEvent, CopyStatus, int> ValidCopyTransitions => new()
    {
        { CopyStatus.Available, CopyEvent.Reserve, CopyStatus.Reserved, -1 },
        { CopyStatus.Reserved, CopyEvent.ReleaseReservation, CopyStatus.Available, +1 },
        { CopyStatus.Reserved, CopyEvent.BorrowFromReservation, CopyStatus.Borrowed, 0 },
        { CopyStatus.Available, CopyEvent.BorrowAtCounter, CopyStatus.Borrowed, -1 },
        { CopyStatus.Borrowed, CopyEvent.ReturnGood, CopyStatus.Available, +1 },
        { CopyStatus.Borrowed, CopyEvent.ReturnDamagedOrLost, CopyStatus.Withdrawn, 0 },
    };

    [Theory]
    [MemberData(nameof(ValidCopyTransitions))]
    public void BR_09_BR_18_Copy_ValidTransition_HasExpectedStatusAndStockDelta(
        CopyStatus from, CopyEvent ev, CopyStatus to, int delta)
    {
        var result = CopyStateMachine.Apply(from, ev);

        Assert.True(result.IsSuccess);
        Assert.Equal(new CopyTransition(to, delta), result.Value);
    }

    [Fact]
    public void BR_09_Copy_EveryOtherStatusEventPair_IsRejected_ExactlyTheComplementOfValidTable()
    {
        var valid = ValidCopyTransitions.Select(d => ((CopyStatus)d[0], (CopyEvent)d[1])).ToHashSet();
        var checkedPairs = 0;

        foreach (var status in Enum.GetValues<CopyStatus>())
            foreach (var ev in Enum.GetValues<CopyEvent>())
            {
                checkedPairs++;
                Assert.Equal(valid.Contains((status, ev)), CopyStateMachine.Apply(status, ev).IsSuccess);
            }

        Assert.Equal(4 * 6, checkedPairs);
    }

    [Theory]
    [InlineData(CopyStatus.Reserved, CopyEvent.Reserve)]
    [InlineData(CopyStatus.Borrowed, CopyEvent.Reserve)]
    [InlineData(CopyStatus.Withdrawn, CopyEvent.Reserve)]
    [InlineData(CopyStatus.Reserved, CopyEvent.BorrowAtCounter)]
    [InlineData(CopyStatus.Available, CopyEvent.BorrowFromReservation)]
    public void BR_39_Copy_AcquiringUnavailableCopy_IsCopyNotAvailable_409(CopyStatus from, CopyEvent ev)
    {
        var v = CopyStateMachine.Apply(from, ev).Violation!;

        Assert.Equal(ApiErrorCodes.CopyNotAvailable, v.Code);
        Assert.Equal(ViolationKind.Conflict, v.Kind);
    }

    [Theory]
    [InlineData(CopyStatus.Available, CopyEvent.ReleaseReservation)]
    [InlineData(CopyStatus.Borrowed, CopyEvent.ReleaseReservation)]
    [InlineData(CopyStatus.Available, CopyEvent.ReturnGood)]
    [InlineData(CopyStatus.Withdrawn, CopyEvent.ReturnDamagedOrLost)]
    public void BR_39_Copy_ReleasingCopyAlreadyChangedByAnotherTransaction_IsConcurrencyConflict(CopyStatus from, CopyEvent ev)
    {
        var v = CopyStateMachine.Apply(from, ev).Violation!;

        Assert.Equal(ApiErrorCodes.ConcurrencyConflict, v.Code);
        Assert.Equal(ViolationKind.Conflict, v.Kind);
    }

    [Fact]
    public void BR_18_Copy_Withdrawn_IsTerminal()
    {
        foreach (var ev in Enum.GetValues<CopyEvent>())
            Assert.False(CopyStateMachine.Apply(CopyStatus.Withdrawn, ev).IsSuccess);
    }

    // ================= Đơn đặt giữ =================

    public static TheoryData<ReservationStatus, ReservationEvent, ReservationStatus> ValidReservationTransitions => new()
    {
        { ReservationStatus.Pending, ReservationEvent.Confirm, ReservationStatus.Confirmed },
        { ReservationStatus.Pending, ReservationEvent.Reject, ReservationStatus.Rejected },
        { ReservationStatus.Pending, ReservationEvent.Cancel, ReservationStatus.Cancelled },
        { ReservationStatus.Confirmed, ReservationEvent.Cancel, ReservationStatus.Cancelled },
        { ReservationStatus.Pending, ReservationEvent.Expire, ReservationStatus.Expired },
        { ReservationStatus.Confirmed, ReservationEvent.Expire, ReservationStatus.Expired },
        { ReservationStatus.Confirmed, ReservationEvent.Complete, ReservationStatus.Completed },
    };

    [Theory]
    [MemberData(nameof(ValidReservationTransitions))]
    public void BR_04_BR_13_BR_14_Reservation_ValidTransition(ReservationStatus from, ReservationEvent ev, ReservationStatus to)
    {
        var result = ReservationStateMachine.Apply(from, ev);

        Assert.True(result.IsSuccess);
        Assert.Equal(to, result.Value);
    }

    [Fact]
    public void BR_14_Reservation_EveryOtherStatusEventPair_IsRejected_ExactlyTheComplementOfValidTable()
    {
        var valid = ValidReservationTransitions.Select(d => ((ReservationStatus)d[0], (ReservationEvent)d[1])).ToHashSet();
        var checkedPairs = 0;

        foreach (var status in Enum.GetValues<ReservationStatus>())
            foreach (var ev in Enum.GetValues<ReservationEvent>())
            {
                checkedPairs++;
                var result = ReservationStateMachine.Apply(status, ev);
                Assert.Equal(valid.Contains((status, ev)), result.IsSuccess);
                if (!result.IsSuccess)
                {
                    Assert.Equal(ApiErrorCodes.ReservationNotActionable, result.Violation!.Code);
                    Assert.Equal(ViolationKind.Conflict, result.Violation.Kind);
                }
            }

        Assert.Equal(6 * 5, checkedPairs);
    }

    [Theory]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Rejected)]
    [InlineData(ReservationStatus.Expired)]
    public void BR_14_Reservation_FinalStatuses_RejectEveryEvent(ReservationStatus final)
    {
        foreach (var ev in Enum.GetValues<ReservationEvent>())
            Assert.False(ReservationStateMachine.Apply(final, ev).IsSuccess);
    }

    [Fact]
    public void BR_13_Reservation_PendingCannotBeCompleted_OnlyConfirmedCan()
    {
        Assert.False(ReservationStateMachine.Apply(ReservationStatus.Pending, ReservationEvent.Complete).IsSuccess);
        Assert.True(ReservationStateMachine.Apply(ReservationStatus.Confirmed, ReservationEvent.Complete).IsSuccess);
    }

    [Fact]
    public void BR_14_Reservation_OnlyPendingCanBeRejected_NotConfirmed()
    {
        Assert.True(ReservationStateMachine.Apply(ReservationStatus.Pending, ReservationEvent.Reject).IsSuccess);
        Assert.False(ReservationStateMachine.Apply(ReservationStatus.Confirmed, ReservationEvent.Reject).IsSuccess);
    }

    [Theory]
    [InlineData(ReservationStatus.Pending, true)]
    [InlineData(ReservationStatus.Confirmed, true)]
    [InlineData(ReservationStatus.Completed, false)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Rejected, false)]
    [InlineData(ReservationStatus.Expired, false)]
    public void BR_15_Reservation_IsOpen_OnlyPendingAndConfirmed(ReservationStatus status, bool open)
    {
        Assert.Equal(open, ReservationStateMachine.IsOpen(status));
    }

    [Theory]
    [InlineData(ReservationEvent.Reject, true)]
    [InlineData(ReservationEvent.Cancel, true)]
    [InlineData(ReservationEvent.Expire, true)]
    [InlineData(ReservationEvent.Confirm, false)]
    [InlineData(ReservationEvent.Complete, false)] // bản sao chuyển Reserved → Borrowed, không trả về kho
    public void BR_09_Reservation_ReleasesCopy_OnlyWhenLeavingWithoutBorrowing(ReservationEvent ev, bool releases)
    {
        Assert.Equal(releases, ReservationStateMachine.ReleasesCopy(ev));
    }

    // ================= Phiếu mượn =================

    [Theory]
    [InlineData(LoanStatus.Borrowed, LoanEvent.MarkOverdue, LoanStatus.Overdue)]
    [InlineData(LoanStatus.Borrowed, LoanEvent.Return, LoanStatus.Returned)]
    [InlineData(LoanStatus.Overdue, LoanEvent.Return, LoanStatus.Returned)]
    public void BR_16_BR_17_Loan_ValidTransition(LoanStatus from, LoanEvent ev, LoanStatus to)
    {
        var result = LoanStateMachine.Apply(from, ev);

        Assert.True(result.IsSuccess);
        Assert.Equal(to, result.Value);
    }

    [Theory]
    [InlineData(LoanStatus.Returned, LoanEvent.Return)]
    [InlineData(LoanStatus.Returned, LoanEvent.MarkOverdue)]
    [InlineData(LoanStatus.Overdue, LoanEvent.MarkOverdue)]
    public void BR_16_Loan_InvalidTransition_IsLoanAlreadyReturned_409(LoanStatus from, LoanEvent ev)
    {
        var v = LoanStateMachine.Apply(from, ev).Violation!;

        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, v.Code);
        Assert.Equal(ViolationKind.Conflict, v.Kind);
    }
}
