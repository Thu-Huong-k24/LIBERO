using LIBERO.Contracts.Reports;

namespace LIBERO.Api.Domain;

/// <summary>Một tháng lịch theo giờ Việt Nam (UTC+7) kèm khoảng UTC <c>[StartUtc, EndUtc)</c>.</summary>
public readonly record struct MonthSlot(int Year, int Month, DateTimeOffset StartUtc, DateTimeOffset EndUtc);

/// <summary>Cửa sổ kỳ hiện tại và kỳ liền trước cùng độ dài theo D-14.</summary>
public sealed record ReportPeriodWindow(
    IReadOnlyList<MonthSlot> Months,
    DateTimeOffset CurrentStartUtc,
    DateTimeOffset CurrentEndUtc,
    DateTimeOffset PreviousStartUtc,
    DateTimeOffset PreviousEndUtc);

/// <summary>
/// Tính các mốc tháng và khoảng so sánh kỳ trước cho dashboard / báo cáo tóm tắt (UC-14, FR-RPT-02/03, D-14, D-19).
/// Dùng ngày lịch giờ Việt Nam UTC+7 qua <see cref="VietnamCalendar"/> để ranh giới tháng/ngày khớp nghiệp vụ và trả UTC cho Npgsql.
/// </summary>
public static class ReportPeriodRules
{
    /// <summary>Trả <paramref name="count"/> tháng liên tiếp tính đến tháng chứa <paramref name="now"/>, theo thứ tự cũ → mới.</summary>
    public static IReadOnlyList<MonthSlot> LastMonths(int count, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var todayVn = VietnamCalendar.ToLocalDate(now);
        var currentMonthStart = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var firstMonth = currentMonthStart.AddMonths(-(count - 1));

        var slots = new MonthSlot[count];
        for (var i = 0; i < count; i++)
        {
            var monthStart = firstMonth.AddMonths(i);
            slots[i] = new MonthSlot(
                monthStart.Year,
                monthStart.Month,
                VietnamCalendar.StartOfDayUtc(monthStart),
                VietnamCalendar.StartOfDayUtc(monthStart.AddMonths(1)));
        }

        return slots;
    }

    /// <summary>
    /// Quy đổi <see cref="ReportRange"/> thành danh sách tháng của kỳ và khoảng so sánh kỳ trước (D-14):
    /// kỳ hiện tại gồm <c>N</c> tháng (<c>Last3Months = 3</c>, <c>Last6Months = 6</c>, <c>ThisYear = số tháng từ đầu năm</c>);
    /// kỳ trước là <c>N</c> tháng liền kề trước đó.
    /// </summary>
    public static ReportPeriodWindow Resolve(ReportRange range, DateTimeOffset now)
    {
        var todayVn = VietnamCalendar.ToLocalDate(now);
        var monthCount = range switch
        {
            ReportRange.Last3Months => 3,
            ReportRange.Last6Months => 6,
            ReportRange.ThisYear => todayVn.Month,
            _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Kỳ báo cáo không hợp lệ.")
        };

        var months = LastMonths(monthCount, now);
        var currentStartDate = new DateOnly(months[0].Year, months[0].Month, 1);
        var currentStartUtc = months[0].StartUtc;
        var currentEndUtc = months[^1].EndUtc;
        var previousStartUtc = VietnamCalendar.StartOfDayUtc(currentStartDate.AddMonths(-monthCount));

        return new ReportPeriodWindow(months, currentStartUtc, currentEndUtc, previousStartUtc, currentStartUtc);
    }
}

