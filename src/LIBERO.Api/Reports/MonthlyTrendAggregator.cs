using LIBERO.Api.Domain;
using LIBERO.Contracts.Reports;

namespace LIBERO.Api.Reports;

/// <summary>Gom chuỗi mốc thời gian UTC thành các điểm xu hướng theo tháng giờ Việt Nam (UTC+7).</summary>
internal static class MonthlyTrendAggregator
{
    internal static IReadOnlyList<MonthlyTrendPointDto> BuildBorrowReturnTrend(
        IReadOnlyList<MonthSlot> slots,
        IEnumerable<DateTimeOffset> borrowDatesUtc,
        IEnumerable<DateTimeOffset> returnDatesUtc)
    {
        var borrowsByMonth = CountByMonth(borrowDatesUtc);
        var returnsByMonth = CountByMonth(returnDatesUtc);

        return slots
            .Select(slot =>
            {
                var key = (slot.Year, slot.Month);
                return new MonthlyTrendPointDto
                {
                    Year = slot.Year,
                    Month = slot.Month,
                    BorrowedCount = borrowsByMonth.GetValueOrDefault(key),
                    ReturnedCount = returnsByMonth.GetValueOrDefault(key)
                };
            })
            .ToArray();
    }

    internal static IReadOnlyList<MonthlyFinePointDto> BuildFineRevenueTrend(
        IReadOnlyList<MonthSlot> slots,
        IEnumerable<(DateTimeOffset PaidAt, decimal Amount)> paidFines)
    {
        var sumsByMonth = new Dictionary<(int Year, int Month), decimal>();
        foreach (var (paidAt, amount) in paidFines)
        {
            var localDate = VietnamCalendar.ToLocalDate(paidAt);
            var key = (localDate.Year, localDate.Month);
            sumsByMonth[key] = sumsByMonth.GetValueOrDefault(key) + amount;
        }

        return slots
            .Select(slot => new MonthlyFinePointDto
            {
                Year = slot.Year,
                Month = slot.Month,
                Amount = sumsByMonth.GetValueOrDefault((slot.Year, slot.Month))
            })
            .ToArray();
    }

    private static Dictionary<(int Year, int Month), int> CountByMonth(IEnumerable<DateTimeOffset> instantsUtc)
    {
        var counts = new Dictionary<(int Year, int Month), int>();
        foreach (var instant in instantsUtc)
        {
            var localDate = VietnamCalendar.ToLocalDate(instant);
            var key = (localDate.Year, localDate.Month);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        return counts;
    }
}

