using LIBERO.Api.Domain;
using LIBERO.Contracts.Reports;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

public class ReportPeriodRulesTests
{
    [Fact]
    public void BE_307_D_14_Resolve_Last3Months_SplitsCurrentAndPreviousWindows()
    {
        var now = VnTime.At(2026, 6, 15, 10, 0);

        var window = ReportPeriodRules.Resolve(ReportRange.Last3Months, now);

        Assert.Equal([(2026, 4), (2026, 5), (2026, 6)], window.Months.Select(m => (m.Year, m.Month)).ToArray());
        Assert.Equal(VnTime.At(2026, 4, 1, 0, 0), window.CurrentStartUtc);
        Assert.Equal(VnTime.At(2026, 7, 1, 0, 0), window.CurrentEndUtc);
        Assert.Equal(VnTime.At(2026, 1, 1, 0, 0), window.PreviousStartUtc);
        Assert.Equal(window.CurrentStartUtc, window.PreviousEndUtc);
    }

    [Fact]
    public void BE_307_D_14_Resolve_Last6Months_CrossesYearBoundary()
    {
        var now = VnTime.At(2026, 2, 20, 8, 30);

        var window = ReportPeriodRules.Resolve(ReportRange.Last6Months, now);

        Assert.Equal(
            [(2025, 9), (2025, 10), (2025, 11), (2025, 12), (2026, 1), (2026, 2)],
            window.Months.Select(m => (m.Year, m.Month)).ToArray());
        Assert.Equal(VnTime.At(2025, 9, 1, 0, 0), window.CurrentStartUtc);
        Assert.Equal(VnTime.At(2026, 3, 1, 0, 0), window.CurrentEndUtc);
        Assert.Equal(VnTime.At(2025, 3, 1, 0, 0), window.PreviousStartUtc);
        Assert.Equal(window.CurrentStartUtc, window.PreviousEndUtc);
    }

    [Fact]
    public void BE_307_D_14_Resolve_ThisYear_JanuaryHasOneMonth_AndComparesWithDecember()
    {
        var now = VnTime.At(2026, 1, 18, 9, 0);

        var window = ReportPeriodRules.Resolve(ReportRange.ThisYear, now);

        Assert.Equal([(2026, 1)], window.Months.Select(m => (m.Year, m.Month)).ToArray());
        Assert.Equal(VnTime.At(2026, 1, 1, 0, 0), window.CurrentStartUtc);
        Assert.Equal(VnTime.At(2026, 2, 1, 0, 0), window.CurrentEndUtc);
        Assert.Equal(VnTime.At(2025, 12, 1, 0, 0), window.PreviousStartUtc);
        Assert.Equal(window.CurrentStartUtc, window.PreviousEndUtc);
    }

    [Fact]
    public void BE_307_D_19_LastMonths_UsesVietnamUtc7MidnightNotUtc()
    {
        // 2026-05-31 17:00 UTC = 2026-06-01 00:00 giờ Việt Nam → thuộc tháng 6/2026.
        var instant = new DateTimeOffset(2026, 5, 31, 17, 0, 0, TimeSpan.Zero);

        var slots = ReportPeriodRules.LastMonths(3, instant);

        Assert.Equal([(2026, 4), (2026, 5), (2026, 6)], slots.Select(s => (s.Year, s.Month)).ToArray());
        Assert.Equal(TimeSpan.Zero, slots[0].StartUtc.Offset);
        Assert.Equal(TimeSpan.Zero, slots[0].EndUtc.Offset);
    }

    // ---- Lab 2: ReportPeriod ----

    [Theory]
    [InlineData(6)]
    [InlineData(12)]
    public void D_14_Resolve_ThisYear_CoversJanuaryToCurrentMonth_AndPreviousWindowOfSameLength(int month)
    {
        var window = ReportPeriodRules.Resolve(ReportRange.ThisYear, VnTime.At(2026, month, 18, 9, 0));

        Assert.Equal(month, window.Months.Count);
        Assert.Equal(VnTime.At(2026, 1, 1, 0, 0), window.CurrentStartUtc);
        Assert.Equal(VnTime.At(2026, 1, 1, 0, 0).ToOffset(TimeSpan.FromHours(7)).AddMonths(-month), window.PreviousStartUtc);
        Assert.Equal(window.CurrentStartUtc, window.PreviousEndUtc);
    }

    [Fact]
    public void D_14_Resolve_Last3Months_InFebruary_CrossesYearBoundary()
    {
        var window = ReportPeriodRules.Resolve(ReportRange.Last3Months, VnTime.At(2026, 2, 10, 9, 0));

        Assert.Equal([(2025, 12), (2026, 1), (2026, 2)], window.Months.Select(m => (m.Year, m.Month)).ToArray());
        Assert.Equal(VnTime.At(2025, 9, 1, 0, 0), window.PreviousStartUtc);
    }

    [Fact]
    public void D_14_Resolve_UnknownRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ReportPeriodRules.Resolve((ReportRange)99, VnTime.At(2026, 12, 18)));
    }
}
