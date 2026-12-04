using LIBERO.Api.Domain;
using Xunit;

namespace LIBERO.Api.Tests.Domain;

/// <summary>BE-310: quy tắc "ngày lịch giờ Việt Nam" (D-05, D-19).</summary>
public class VietnamCalendarTests
{
    [Theory]
    [InlineData("2026-12-20T16:59:59Z", "2026-12-20")] // 23:59:59 giờ VN
    [InlineData("2026-12-20T17:00:00Z", "2026-12-21")] // 00:00:00 giờ VN
    [InlineData("2026-12-21T00:00:00Z", "2026-12-21")]
    [InlineData("2026-12-31T17:00:00Z", "2027-01-01")] // sang năm mới
    public void D_05_ToLocalDate_SwitchesAt1700Utc(string utc, string expectedDate)
    {
        Assert.Equal(DateOnly.Parse(expectedDate), VietnamCalendar.ToLocalDate(DateTimeOffset.Parse(utc)));
    }

    [Fact]
    public void D_05_ToLocalDate_IgnoresInputOffset_UsesAbsoluteInstant()
    {
        // Cùng một thời điểm biểu diễn ở hai offset khác nhau phải cho cùng ngày lịch Việt Nam.
        var inUtc = new DateTimeOffset(2026, 12, 20, 17, 30, 0, TimeSpan.Zero);
        var inNewYork = inUtc.ToOffset(TimeSpan.FromHours(-5));

        Assert.Equal(VietnamCalendar.ToLocalDate(inUtc), VietnamCalendar.ToLocalDate(inNewYork));
        Assert.Equal(new DateOnly(2026, 12, 21), VietnamCalendar.ToLocalDate(inNewYork));
    }

    [Fact]
    public void D_05_FixedOffset_MatchesSystemTimeZone_AsiaHoChiMinh()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var instants = new[]
        {
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 15, 16, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2026, 6, 15, 17, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero),
            new DateTimeOffset(2028, 2, 28, 17, 0, 0, TimeSpan.Zero),
        };

        foreach (var instant in instants)
        {
            var expected = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
            Assert.Equal(expected, VietnamCalendar.ToLocalDate(instant));
        }
        // Việt Nam không có giờ mùa hè: độ lệch luôn +7 nên dùng hằng số là đúng.
        Assert.Equal(TimeSpan.FromHours(7), zone.GetUtcOffset(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal(TimeSpan.FromHours(7), zone.GetUtcOffset(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void D_05_DaysBetween_CountsCalendarDays_NotElapsedHours()
    {
        var a = VnTime.At(2026, 12, 21, 23, 59);
        var b = VnTime.At(2026, 12, 22, 0, 1); // chỉ 2 phút sau nhưng khác ngày lịch

        Assert.Equal(1, VietnamCalendar.DaysBetween(a, b));
        Assert.Equal(-1, VietnamCalendar.DaysBetween(b, a));
        Assert.Equal(0, VietnamCalendar.DaysBetween(VnTime.At(2026, 12, 21, 0, 0), VnTime.At(2026, 12, 21, 23, 59)));
    }
}
