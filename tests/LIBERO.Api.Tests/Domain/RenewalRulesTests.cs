using LIBERO.Api.Domain;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Loans;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: điều kiện gia hạn (BR-03, FR-REN-01).</summary>
public class RenewalRulesTests
{
    private static readonly DateTimeOffset Due = VnTime.At(2026, 12, 21, 10, 0);

    private static RenewalContext Ctx(
        LoanStatus status = LoanStatus.Borrowed, int renewCount = 0, DateTimeOffset? now = null,
        bool fines = false, bool reservedByOthers = false)
        => new(status, renewCount, Due, now ?? VnTime.At(2026, 12, 15, 9, 0), fines, reservedByOthers);

    [Fact]
    public void FR_REN_01_BR_03_AllConditionsMet_ExtendsDueDateBy7Days_AndRenewCountBecomes1()
    {
        var result = RenewalRules.Evaluate(Ctx());

        Assert.True(result.IsSuccess);
        Assert.Equal(Due.AddDays(7), result.Value.NewDueDate);   // +7 từ DueDate cũ, không phải từ hôm nay
        Assert.Equal(VnTime.At(2026, 12, 28, 10, 0), result.Value.NewDueDate);
        Assert.Equal(1, result.Value.NewRenewCount);
    }

    [Fact]
    public void FR_REN_01_BR_03_RenewalIsBasedOnOldDueDate_NotOnRenewalTime()
    {
        var early = RenewalRules.Evaluate(Ctx(now: VnTime.At(2026, 12, 8))).Value;
        var late = RenewalRules.Evaluate(Ctx(now: VnTime.At(2026, 12, 20))).Value;

        Assert.Equal(early.NewDueDate, late.NewDueDate);
    }

    [Fact]
    public void BR_03_Condition1_AlreadyRenewedOnce_RenewalLimitReached()
    {
        var v = RenewalRules.Evaluate(Ctx(renewCount: 1)).Violation!;

        Assert.Equal(ApiErrorCodes.RenewalLimitReached, v.Code);
        Assert.Equal(ViolationKind.Conflict, v.Kind);
    }

    [Fact]
    public void BR_03_Condition2_OverdueStatus_LoanOverdue()
    {
        var v = RenewalRules.Evaluate(Ctx(status: LoanStatus.Overdue)).Violation!;

        Assert.Equal(ApiErrorCodes.LoanOverdue, v.Code);
    }

    [Fact]
    public void BR_03_BR_05_Condition2_PastDueCalendarDate_LoanOverdue_EvenIfJobHasNotMarkedIt()
    {
        var v = RenewalRules.Evaluate(Ctx(status: LoanStatus.Borrowed, now: VnTime.At(2026, 12, 22, 0, 5))).Violation!;

        Assert.Equal(ApiErrorCodes.LoanOverdue, v.Code);
    }

    [Fact]
    public void BR_03_BR_05_RenewOnTheDueDateItself_IsAllowed_OverdueDaysZero()
    {
        var result = RenewalRules.Evaluate(Ctx(now: VnTime.At(2026, 12, 21, 23, 59)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void BR_03_Condition3_UnpaidFines_ReaderHasUnpaidFines()
    {
        var v = RenewalRules.Evaluate(Ctx(fines: true)).Violation!;

        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, v.Code);
    }

    [Fact]
    public void BR_03_Condition4_ReservedByOthers_BookReservedByOthers()
    {
        var v = RenewalRules.Evaluate(Ctx(reservedByOthers: true)).Violation!;

        Assert.Equal(ApiErrorCodes.BookReservedByOthers, v.Code);
    }

    [Fact]
    public void BR_03_ReturnedLoan_CannotBeRenewed_LoanAlreadyReturned()
    {
        var v = RenewalRules.Evaluate(Ctx(status: LoanStatus.Returned)).Violation!;

        Assert.Equal(ApiErrorCodes.LoanAlreadyReturned, v.Code);
    }

    [Fact]
    public void BR_03_ChecksInDocumentedOrder_1_2_3_4()
    {
        // Vi phạm cả bốn điều kiện: phải báo điều kiện (1) trước.
        var all = Ctx(status: LoanStatus.Overdue, renewCount: 1, fines: true, reservedByOthers: true);
        Assert.Equal(ApiErrorCodes.RenewalLimitReached, RenewalRules.Evaluate(all).Violation!.Code);

        var from2 = Ctx(status: LoanStatus.Overdue, fines: true, reservedByOthers: true);
        Assert.Equal(ApiErrorCodes.LoanOverdue, RenewalRules.Evaluate(from2).Violation!.Code);

        var from3 = Ctx(fines: true, reservedByOthers: true);
        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, RenewalRules.Evaluate(from3).Violation!.Code);
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    public void FR_REN_01_BR_03_CanRenew_MatchesEvaluate(bool renewed, bool fines, bool reserved, bool expected)
    {
        var ctx = Ctx(renewCount: renewed ? 1 : 0, fines: fines, reservedByOthers: reserved);

        Assert.Equal(expected, RenewalRules.CanRenew(ctx));
    }

    [Fact]
    public void BR_03_BR_40_RenewCountNeverExceedsOne_AfterSuccessfulRenewal()
    {
        var first = RenewalRules.Evaluate(Ctx()).Value;
        var second = RenewalRules.Evaluate(Ctx(renewCount: first.NewRenewCount));

        Assert.Equal(1, first.NewRenewCount);
        Assert.False(second.IsSuccess);
    }

    [Fact]
    public void BR_03_RenewCountAboveLimit_RenewalLimitReached()
    {
        var v = RenewalRules.Evaluate(Ctx(renewCount: 2)).Violation!;

        Assert.Equal(ApiErrorCodes.RenewalLimitReached, v.Code);
    }
}
