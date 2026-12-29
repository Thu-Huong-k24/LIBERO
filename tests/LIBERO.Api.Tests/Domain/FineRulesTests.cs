using LIBERO.Api.Domain;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Loans;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: tính tiền khi trả (BR-05, BR-06, BR-09, BR-18, BR-40, AC-06, AC-08).</summary>
public class FineRulesTests
{
    private static readonly DateTimeOffset Due = VnTime.At(2026, 12, 21, 10, 0);
    private const decimal Rate = 5000m;

    private static ReturnSettlement Settle(ReturnCondition condition, DateTimeOffset returned, decimal price = 100000m)
        => FineRules.SettleReturn(Due, returned, condition, price, Rate);

    // ---- BR-06 ----

    [Theory]
    [InlineData(100000, 120000)]
    [InlineData(0, 20000)]
    [InlineData(250500, 270500)]
    public void FR_DESK_06_BR_06_Compensation_Is100PercentPricePlus20000(int price, int expected)
    {
        Assert.Equal((decimal)expected, FineRules.Compensation(price));
    }

    [Fact]
    public void BR_06_Compensation_RejectsNegativePrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FineRules.Compensation(-1m));
    }

    // ---- Trả bình thường ----

    [Fact]
    public void FR_DESK_05_BR_05_AC_08_ReturnOnDueDate_Good_NoFine_CopyBackToStock()
    {
        var s = Settle(ReturnCondition.Good, VnTime.At(2026, 12, 21, 23, 59));

        Assert.Equal(0, s.OverdueDays);
        Assert.Empty(s.Fines);
        Assert.Equal(0m, s.Total);
        Assert.Equal(new CopyTransition(CopyStatus.Available, +1), s.Copy);
    }

    [Fact]
    public void FR_DESK_05_BR_05_AC_08_ReturnOneDayLate_Good_ExactlyOneFineRate()
    {
        var s = Settle(ReturnCondition.Good, VnTime.At(2026, 12, 22, 8, 0));

        Assert.Equal(1, s.OverdueDays);
        var fine = Assert.Single(s.Fines);
        Assert.Equal(new FineLine(FineType.Overdue, 5000m), fine);
        Assert.Equal(5000m, s.Total);
        Assert.Equal(new CopyTransition(CopyStatus.Available, +1), s.Copy);
    }

    [Fact]
    public void FR_DESK_05_BR_05_ReturnEarly_Good_NoFine()
    {
        var s = Settle(ReturnCondition.Good, VnTime.At(2026, 12, 10));

        Assert.Empty(s.Fines);
    }

    // ---- Hỏng / mất ----

    [Fact]
    public void FR_DESK_06_BR_06_BR_18_AC_06_DamagedOnTime_CompensationOnly_CopyWithdrawn_NoStockBack()
    {
        var s = Settle(ReturnCondition.Damaged, VnTime.At(2026, 12, 21, 9, 0), price: 100000m);

        var fine = Assert.Single(s.Fines);
        Assert.Equal(new FineLine(FineType.Damaged, 120000m), fine);
        Assert.Equal(120000m, s.Total);
        Assert.Equal(new CopyTransition(CopyStatus.Withdrawn, 0), s.Copy);
    }

    [Fact]
    public void FR_DESK_06_BR_06_BR_18_AC_06_LostOnTime_CompensationOnly_CopyWithdrawn()
    {
        var s = Settle(ReturnCondition.Lost, VnTime.At(2026, 12, 21, 9, 0), price: 80000m);

        Assert.Equal([new FineLine(FineType.Lost, 100000m)], s.Fines);
        Assert.Equal(new CopyTransition(CopyStatus.Withdrawn, 0), s.Copy);
    }

    [Fact]
    public void FR_DESK_06_BR_05_BR_06_AC_06_LostAndLate_TwoFines_TotalIsSum()
    {
        // Trễ 3 ngày (15.000) và mất sách giá 100.000 (đền 120.000): hai khoản, tổng 135.000.
        var s = Settle(ReturnCondition.Lost, VnTime.At(2026, 12, 24, 9, 0), price: 100000m);

        Assert.Equal(3, s.OverdueDays);
        Assert.Equal([new FineLine(FineType.Overdue, 15000m), new FineLine(FineType.Lost, 120000m)], s.Fines);
        Assert.Equal(135000m, s.Total);
    }

    [Fact]
    public void BR_06_BR_40_Damaged_ZeroPriceBook_StillChargesProcessingFee_AmountPositive()
    {
        var s = Settle(ReturnCondition.Damaged, VnTime.At(2026, 12, 21, 9, 0), price: 0m);

        Assert.Equal(20000m, Assert.Single(s.Fines).Amount);
    }

    [Theory]
    [InlineData(ReturnCondition.Good, 0)]
    [InlineData(ReturnCondition.Good, 4)]
    [InlineData(ReturnCondition.Damaged, 0)]
    [InlineData(ReturnCondition.Damaged, 4)]
    [InlineData(ReturnCondition.Lost, 0)]
    [InlineData(ReturnCondition.Lost, 4)]
    public void BR_40_EveryFineLine_HasPositiveAmount(ReturnCondition condition, int daysLate)
    {
        var s = Settle(condition, Due.AddDays(daysLate));

        Assert.All(s.Fines, f => Assert.True(f.Amount > 0));
        Assert.Equal(s.Fines.Count == 0, s.Total == 0);
    }

    [Fact]
    public void BR_05_BR_35_SettleReturn_UsesProvidedFineRate()
    {
        var s = FineRules.SettleReturn(Due, VnTime.At(2026, 12, 23, 9, 0), ReturnCondition.Good, 100000m, fineRate: 2000m);

        Assert.Equal(4000m, Assert.Single(s.Fines).Amount);
    }

    // ---- Tác động bản sao/tồn kho (BR-09, BR-18) ----

    [Theory]
    [InlineData(ReturnCondition.Good, CopyStatus.Available, 1)]
    [InlineData(ReturnCondition.Damaged, CopyStatus.Withdrawn, 0)]
    [InlineData(ReturnCondition.Lost, CopyStatus.Withdrawn, 0)]
    public void BR_09_BR_18_ReturnCondition_DecidesCopyStatusAndStockDelta(ReturnCondition c, CopyStatus status, int delta)
    {
        var s = Settle(c, Due);

        Assert.Equal(new CopyTransition(status, delta), s.Copy);
    }

    // ---- Lab 2: SettleReturn ----

    [Fact]
    public void BR_05_BR_09_SettleReturn_GoodThreeDaysLate_OverdueFineOnly_CopyBackToStock()
    {
        var s = Settle(ReturnCondition.Good, Due.AddDays(3), price: 380000m);

        Assert.Equal([new FineLine(FineType.Overdue, 15000m)], s.Fines);
        Assert.Equal(new CopyTransition(CopyStatus.Available, +1), s.Copy);
    }

    [Fact]
    public void AC_06_BR_05_BR_06_SettleReturn_DamagedThreeDaysLate_TwoFines_Total415000()
    {
        var s = Settle(ReturnCondition.Damaged, Due.AddDays(3), price: 380000m);

        Assert.Equal([new FineLine(FineType.Overdue, 15000m), new FineLine(FineType.Damaged, 400000m)], s.Fines);
        Assert.Equal(415000m, s.Total);
        Assert.Equal(new CopyTransition(CopyStatus.Withdrawn, 0), s.Copy);
    }

    [Fact]
    public void BR_06_SettleReturn_NegativePrice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Settle(ReturnCondition.Damaged, Due, price: -1m));
    }

    [Fact]
    public void BR_05_SettleReturn_NegativeFineRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FineRules.SettleReturn(Due, Due, ReturnCondition.Damaged, 380000m, fineRate: -1m));
    }

    [Fact]
    public void BR_18_SettleReturn_UnknownCondition_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Settle((ReturnCondition)99, Due));
    }
}
