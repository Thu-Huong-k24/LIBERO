using LIBERO.Api.Domain;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: điều kiện mượn tại quầy (BR-01, BR-07, BR-12, D-04, AC-03).</summary>
public class BorrowEligibilityTests
{
    private static readonly BusinessParameters P = BusinessParameters.Default;

    private static BorrowEligibilityContext Reader(
        UserStatus status = UserStatus.Active, int active = 0, int overdue = 0, decimal fines = 0m)
        => new(status, active, overdue, fines);

    [Fact]
    public void FR_DESK_01_BR_07_ActiveReaderWithNothingOwed_IsEligible()
    {
        Assert.Null(BorrowEligibility.Check(Reader(), P));
    }

    [Fact]
    public void FR_DESK_01_BR_07_AC_03_LockedAccount_AccountLocked_409()
    {
        var v = BorrowEligibility.Check(Reader(UserStatus.Locked), P)!;

        Assert.Equal(ApiErrorCodes.AccountLocked, v.Code);
        Assert.Equal(ViolationKind.Conflict, v.Kind); // D-04: ở kiểm tra điều kiện mượn là 409
        Assert.Equal("Tài khoản độc giả đang bị khóa.", v.Message);
    }

    [Fact]
    public void FR_DESK_01_BR_05_BR_07_AC_03_UnpaidFines_409_WithAmountInMessage()
    {
        var v = BorrowEligibility.Check(Reader(fines: 50000m), P)!;

        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, v.Code);
        Assert.Equal("Tài khoản nợ phạt 50.000 ₫. Cần thanh toán trước khi mượn.", v.Message);
    }

    [Fact]
    public void FR_DESK_01_BR_07_BR_17_AC_03_OverdueLoan_ReaderHasOverdueLoans_EvenWithoutFineRecord()
    {
        var v = BorrowEligibility.Check(Reader(overdue: 2), P)!;

        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, v.Code);
        Assert.Contains("2 sách quá hạn", v.Message);
    }

    [Theory]
    [InlineData(4, true)]   // 4 + 1 = 5 = MaxBooks → được
    [InlineData(5, false)]  // 5 + 1 = 6 > 5 → vượt
    [InlineData(7, false)]
    public void FR_DESK_01_BR_01_AC_03_LoanLimit_Boundary(int active, bool eligible)
    {
        var v = BorrowEligibility.Check(Reader(active: active), P);

        Assert.Equal(eligible, v is null);
        if (!eligible) Assert.Equal(ApiErrorCodes.LoanLimitExceeded, v!.Code);
    }

    [Theory]
    [InlineData(0, 5, true)]
    [InlineData(2, 3, true)]
    [InlineData(2, 4, false)]
    [InlineData(4, 2, false)]
    public void FR_DESK_03_BR_01_BR_12_BatchOfCopies_MustFitRemainingQuota(int active, int requested, bool eligible)
    {
        var v = BorrowEligibility.Check(Reader(active: active), P, requested);

        Assert.Equal(eligible, v is null);
        if (!eligible) Assert.Equal(ApiErrorCodes.LoanLimitExceeded, v!.Code);
    }

    [Fact]
    public void BR_35_LoanLimit_FollowsConfiguredMaxBooks()
    {
        var strict = P with { MaxBooks = 2 };

        Assert.Null(BorrowEligibility.Check(Reader(active: 1), strict));
        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, BorrowEligibility.Check(Reader(active: 2), strict)!.Code);
    }

    // ---- Thứ tự kiểm tra cố định của D-04 ----

    [Fact]
    public void D_04_Order_LockedBeatsEverything()
    {
        var v = BorrowEligibility.Check(Reader(UserStatus.Locked, active: 9, overdue: 3, fines: 1000m), P)!;

        Assert.Equal(ApiErrorCodes.AccountLocked, v.Code);
    }

    [Fact]
    public void D_04_Order_FinesBeatOverdueAndLimit()
    {
        var v = BorrowEligibility.Check(Reader(active: 9, overdue: 3, fines: 1000m), P)!;

        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, v.Code);
    }

    [Fact]
    public void D_04_Order_OverdueBeatsLimit()
    {
        var v = BorrowEligibility.Check(Reader(active: 9, overdue: 3), P)!;

        Assert.Equal(ApiErrorCodes.ReaderHasOverdueLoans, v.Code);
    }

    [Fact]
    public void BR_29_AccountLocked_ForReader_UsesTextFromSrs()
    {
        var v = Violations.AccountLocked(ViolationKind.Forbidden);

        Assert.Equal(ViolationKind.Forbidden, v.Kind);
        Assert.Equal("Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Admin", v.Message);
    }

    // ---- BR-12 ----

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(2, 1, 2)]
    [InlineData(5, 0, 0)]
    [InlineData(4, 3, 0)] // không bao giờ âm
    public void FR_DESK_02_BR_12_MaximumAdditionalBooks_Formula(int active, int cart, int expected)
    {
        Assert.Equal(expected, BorrowEligibility.MaximumAdditionalBooks(active, cart, P));
    }

    [Theory]
    [InlineData(100000, "100.000 ₫")]
    [InlineData(5000, "5.000 ₫")]
    [InlineData(0, "0 ₫")]
    [InlineData(1234567, "1.234.567 ₫")]
    public void Money_FormatsWithDotsRegardlessOfMachineCulture(int amount, string expected)
    {
        Assert.Equal(expected, Violations.Money(amount));
    }

    [Fact]
    public void BR_35_BusinessParameters_Defaults_And_Validation()
    {
        Assert.Equal((5, 14, 5000m, 72), (P.MaxBooks, P.LoanDays, P.FineRate, P.ReserveHours));
        Assert.True(P.IsValid);
        Assert.False((P with { MaxBooks = 0 }).IsValid);
        Assert.False((P with { LoanDays = -1 }).IsValid);
        Assert.False((P with { FineRate = 0 }).IsValid);
        Assert.False((P with { ReserveHours = 0 }).IsValid);
        Assert.Equal(7, BusinessParameters.RenewDays);
        Assert.Equal(1, BusinessParameters.MaxRenewals);
        Assert.Equal(20000m, BusinessParameters.ProcessingFee);
    }

    // ---- Lab 2: BorrowCheck ----

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BR_01_Check_NonPositiveRequestedCount_Throws(int requested)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BorrowEligibility.Check(Reader(), P, requested));
    }

    [Fact]
    public void BR_07_SmallestPositiveFine_BlocksBorrowing()
    {
        var v = BorrowEligibility.Check(Reader(fines: 0.01m), P)!;

        Assert.Equal(ApiErrorCodes.ReaderHasUnpaidFines, v.Code);
    }

    [Fact]
    public void BR_01_ThreeActivePlusThreeRequested_ExceedsLimit()
    {
        var v = BorrowEligibility.Check(Reader(active: 3), P, 3)!;

        Assert.Equal(ApiErrorCodes.LoanLimitExceeded, v.Code);
    }
}
