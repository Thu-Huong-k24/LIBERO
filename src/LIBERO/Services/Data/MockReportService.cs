using LIBERO.Data.Mock;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockReportService : IReportService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(180);

    public async Task<ServiceResult<ReportData>> GetReportAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        return ServiceResult<ReportData>.Ok(Build(period));
    }

    public async Task<ServiceResult<AdminOverview>> GetAdminOverviewAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var users = MockDataSeed.Users;
        var months = BuildMonths(6);
        var current = months[^1];
        return ServiceResult<AdminOverview>.Ok(new AdminOverview(
            users.Count,
            users.Count(u => !u.IsActive),
            users.Count(u => u.Role == UserRole.Reader),
            users.Count(u => u.Role == UserRole.Librarian),
            users.Count(u => u.Role == UserRole.Admin),
            current.FinesCollected,
            current.Borrowed,
            months,
            MockDataSeed.AuditLog.OrderByDescending(e => e.Time).ThenByDescending(e => e.Id).Take(5).ToList()));
    }

    /// <summary>Số tháng của kỳ báo cáo, tính đến tháng hiện tại của dữ liệu mẫu.</summary>
    public static int MonthCount(ReportPeriod period) => period switch
    {
        ReportPeriod.Last3Months => 3,
        ReportPeriod.Last6Months => 6,
        _ => MockDataSeed.Now.Month
    };

    private static IReadOnlyList<MonthlyPoint> BuildMonths(int count)
    {
        var first = new DateTime(MockDataSeed.Now.Year, MockDataSeed.Now.Month, 1).AddMonths(-(count - 1));
        var points = new List<MonthlyPoint>();
        for (var i = 0; i < count; i++)
        {
            var month = first.AddMonths(i);
            bool In(DateTime? d) => d != null && d.Value.Year == month.Year && d.Value.Month == month.Month;
            points.Add(new MonthlyPoint(
                month,
                MockDataSeed.Loans.Count(l => In(l.BorrowDate)),
                MockDataSeed.Loans.Count(l => In(l.ReturnDate)),
                MockDataSeed.Loans.Where(l => l.IsFinePaid && In(l.FinePaidAt)).Sum(l => l.Fine)));
        }

        return points;
    }

    private static ReportData Build(ReportPeriod period)
    {
        var months = BuildMonths(MonthCount(period));
        var all = BuildMonths(Math.Max(2, MonthCount(period)));
        var current = all[^1];
        var previous = all[^2];
        var from = months[0].Month;

        var top = MockDataSeed.Loans
            .Where(l => l.BorrowDate >= from)
            .GroupBy(l => l.BookId)
            .Select(g => new TopBookRow(g.Key, g.First().BookTitle, g.Count()))
            .OrderByDescending(r => r.Loans)
            .ThenBy(r => r.Title, StringComparer.CurrentCulture)
            .Take(5)
            .ToList();

        var overdue = MockDataSeed.Loans
            .Where(l => l.Status == LoanStatus.Overdue)
            .Select(l => new OverdueRow(l.Id, l.BookTitle, l.BorrowerName, l.DueDate, LoanPolicy.DaysLate(l.DueDate, MockDataSeed.Now), l.Fine))
            .OrderByDescending(r => r.DaysLate)
            .ThenBy(r => r.LoanId, StringComparer.Ordinal)
            .ToList();

        return new ReportData(period, months, current.Borrowed, previous.Borrowed, overdue.Count, current.FinesCollected, previous.FinesCollected, top, overdue);
    }
}
