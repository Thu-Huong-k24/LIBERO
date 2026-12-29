using LIBERO.Api.Domain;
using LIBERO.Contracts.Loans;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: công thức thời gian và phạt trễ (BR-02, BR-05, BR-17, D-05, AC-08). Không cần DB.</summary>
public class LoanRulesTests
{
    private static readonly DateTimeOffset Due = VnTime.At(2026, 12, 21, 10, 0);

    // ---- BR-02 ----

    [Fact]
    public void FR_DESK_03_BR_02_DueDate_IsBorrowDatePlus14Days()
    {
        var borrowed = VnTime.At(2026, 12, 7, 9, 30);

        Assert.Equal(VnTime.At(2026, 12, 21, 9, 30), LoanRules.DueDate(borrowed, 14));
    }

    [Fact]
    public void BR_02_BR_35_DueDate_UsesConfiguredLoanDays()
    {
        Assert.Equal(VnTime.At(2026, 12, 14, 9, 0), LoanRules.DueDate(VnTime.At(2026, 12, 7, 9, 0), 7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void BR_02_DueDate_RejectsNonPositiveLoanDays(int days)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LoanRules.DueDate(VnTime.At(2026, 12, 7), days));
    }

    // ---- BR-05 / AC-08: ngày lịch giờ Việt Nam ----

    [Fact]
    public void FR_DESK_05_BR_05_AC_08_ReturnOnDueDate_ZeroOverdueDays_NoFine()
    {
        // Trả sau giờ hạn nhưng vẫn trong chính ngày DueDate (23:59) → OverdueDays = 0.
        var returned = VnTime.At(2026, 12, 21, 23, 59, 59);

        Assert.Equal(0, LoanRules.OverdueDays(Due, returned));
        Assert.Equal(0m, LoanRules.LateFine(LoanRules.OverdueDays(Due, returned), 5000m));
    }

    [Fact]
    public void FR_DESK_05_BR_05_AC_08_ReturnOneCalendarDayLate_IsExactlyOneFineRate()
    {
        var returned = VnTime.At(2026, 12, 22, 9, 0);

        var days = LoanRules.OverdueDays(Due, returned);

        Assert.Equal(1, days);
        Assert.Equal(5000m, LoanRules.LateFine(days, 5000m));
    }

    [Fact]
    public void BR_05_Midnight_Boundary_OneMinuteAcrossMidnight_CountsAsOneDay()
    {
        // Hạn 21/12 lúc 23:59, trả 22/12 lúc 00:00 (chỉ 1 phút sau): sang ngày lịch mới → trễ 1 ngày.
        var due = VnTime.At(2026, 12, 21, 23, 59);

        Assert.Equal(1, LoanRules.OverdueDays(due, VnTime.At(2026, 12, 22, 0, 0)));
        Assert.Equal(0, LoanRules.OverdueDays(due, VnTime.At(2026, 12, 21, 23, 59, 59)));
    }

    [Fact]
    public void BR_05_D_05_UsesVietnamDate_NotUtcDate()
    {
        // Hạn = 21/12 03:00 giờ VN (= 20/12 20:00 UTC). Trả 21/12 17:00 giờ VN (= 21/12 10:00 UTC).
        // Theo ngày UTC sẽ ra 1 ngày trễ; theo ngày lịch Việt Nam là cùng ngày 21/12 → 0.
        var due = VnTime.At(2026, 12, 21, 3, 0);
        var returned = VnTime.At(2026, 12, 21, 17, 0);

        Assert.Equal(0, LoanRules.OverdueDays(due, returned));
    }

    [Fact]
    public void BR_05_D_05_ReturnAt0030Vietnam_IsPreviousDayInUtc_ButStillNextDayLocal()
    {
        // 22/12 00:30 giờ VN = 21/12 17:30 UTC: ngày UTC vẫn là 21/12 nhưng ngày lịch Việt Nam là 22/12 → trễ 1 ngày.
        var returned = VnTime.At(2026, 12, 22, 0, 30);

        Assert.Equal(new DateTimeOffset(2026, 12, 21, 17, 30, 0, TimeSpan.Zero), returned);
        Assert.Equal(1, LoanRules.OverdueDays(Due, returned));
    }

    [Theory]
    [InlineData(2, 10000)]
    [InlineData(3, 15000)]
    [InlineData(30, 150000)]
    public void BR_05_LateFine_IsOverdueDaysTimesFineRate(int days, int expected)
    {
        Assert.Equal((decimal)expected, LoanRules.LateFine(days, 5000m));
    }

    [Fact]
    public void BR_05_BR_35_LateFine_UsesConfiguredFineRate()
    {
        Assert.Equal(6000m, LoanRules.LateFine(2, 3000m));
    }

    [Fact]
    public void BR_05_ReturnBeforeDueDate_NeverNegative()
    {
        Assert.Equal(0, LoanRules.OverdueDays(Due, VnTime.At(2026, 12, 1)));
    }

    [Fact]
    public void BR_05_LateFine_RejectsNegativeInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LoanRules.LateFine(-1, 5000m));
        Assert.Throws<ArgumentOutOfRangeException>(() => LoanRules.LateFine(1, -1m));
    }

    // ---- BR-17 ----

    [Fact]
    public void FR_DESK_04_BR_17_ProvisionalFine_IsOverdueDaysUntilNowTimesRate()
    {
        var now = VnTime.At(2026, 12, 24, 8, 0); // trễ 3 ngày lịch

        Assert.Equal(15000m, LoanRules.ProvisionalFine(Due, now, 5000m));
    }

    [Fact]
    public void BR_17_ProvisionalFine_IsZeroBeforeOrOnDueDate()
    {
        Assert.Equal(0m, LoanRules.ProvisionalFine(Due, VnTime.At(2026, 12, 21, 23, 0), 5000m));
        Assert.Equal(0m, LoanRules.ProvisionalFine(Due, VnTime.At(2026, 12, 10), 5000m));
    }

    [Theory]
    [InlineData(LoanStatus.Borrowed, 21, 23, LoanStatus.Borrowed)]   // vẫn trong ngày hạn
    [InlineData(LoanStatus.Borrowed, 22, 0, LoanStatus.Overdue)]     // sang ngày lịch mới
    [InlineData(LoanStatus.Overdue, 22, 0, LoanStatus.Overdue)]      // idempotent
    [InlineData(LoanStatus.Returned, 25, 0, LoanStatus.Returned)]    // phiếu đã trả không đổi
    public void BR_17_StatusAt_MarksOverdueOnlyAfterDueCalendarDate(LoanStatus current, int day, int hour, LoanStatus expected)
    {
        Assert.Equal(expected, LoanRules.StatusAt(current, Due, VnTime.At(2026, 12, day, hour, 0)));
    }

    // ---- Lab 2: OverdueDays / LateFine ----

    [Fact]
    public void BR_05_D_05_OverdueDays_ThirtyCalendarDaysLate()
    {
        Assert.Equal(30, LoanRules.OverdueDays(Due, Due.AddDays(30)));
    }

    [Fact]
    public void BR_05_D_05_OverdueDays_SameInstantWithDifferentOffsets_GivesSameResult()
    {
        var utc = new DateTimeOffset(2026, 12, 21, 17, 30, 0, TimeSpan.Zero); // 22/12 00:30 giờ VN
        var vietnam = utc.ToOffset(TimeSpan.FromHours(7));

        Assert.Equal(1, LoanRules.OverdueDays(Due, utc));
        Assert.Equal(1, LoanRules.OverdueDays(Due.ToOffset(TimeSpan.FromHours(7)), vietnam));
    }

    [Theory]
    [InlineData(14, 5000, 70000)]
    [InlineData(14, 10000, 140000)]
    [InlineData(3, 0, 0)]
    public void BR_05_LateFine_BoundaryAndConfiguredRates(int days, int rate, int expected)
    {
        Assert.Equal((decimal)expected, LoanRules.LateFine(days, rate));
    }
}
