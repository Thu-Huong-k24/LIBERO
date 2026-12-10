using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Loans;
using LIBERO.Contracts.Reports;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Reports;

public interface IReportSummaryService
{
    /// <summary>CONTRACT_MAPPING #40, UC-14, FR-RPT-03/04, D-14.</summary>
    Task<ReportSummaryDto> GetSummaryAsync(ReportSummaryQuery query, CancellationToken ct = default);
}

/// <summary>Tổng hợp KPI, xu hướng mượn/trả, top sách, danh sách quá hạn và doanh thu phạt theo kỳ (UC-14).</summary>
public sealed class ReportSummaryService(
    LiberoDbContext db,
    LoanQueries loanQueries,
    TimeProvider clock) : IReportSummaryService
{
    private const int TopBooksLimit = 5;

    public async Task<ReportSummaryDto> GetSummaryAsync(ReportSummaryQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!Enum.IsDefined(query.Range))
        {
            throw ApiException.Validation(new Dictionary<string, string[]>
            {
                [nameof(ReportSummaryQuery.Range)] = ["Kỳ báo cáo không hợp lệ."]
            });
        }

        var now = clock.GetUtcNow();
        var window = ReportPeriodRules.Resolve(query.Range, now);

        var borrowDates = await db.Loans
            .AsNoTracking()
            .Where(l => l.BorrowDate >= window.PreviousStartUtc && l.BorrowDate < window.CurrentEndUtc)
            .Select(l => l.BorrowDate)
            .ToListAsync(ct);

        var currentBorrowDates = borrowDates
            .Where(d => d >= window.CurrentStartUtc && d < window.CurrentEndUtc)
            .ToList();
        var currentBorrows = currentBorrowDates.Count;
        var prevBorrows = borrowDates.Count(d => d >= window.PreviousStartUtc && d < window.PreviousEndUtc);

        var currentReturnDates = await db.Loans
            .AsNoTracking()
            .Where(l => l.ReturnDate >= window.CurrentStartUtc && l.ReturnDate < window.CurrentEndUtc)
            .Select(l => l.ReturnDate!.Value)
            .ToListAsync(ct);

        var dueLoans = await db.Loans
            .AsNoTracking()
            .Where(l => l.DueDate >= window.PreviousStartUtc && l.DueDate < window.CurrentEndUtc)
            .Select(l => new { l.LoanId, l.Status, l.DueDate, l.ReturnDate })
            .ToListAsync(ct);

        var currentDueLoans = dueLoans
            .Where(l => l.DueDate >= window.CurrentStartUtc && l.DueDate < window.CurrentEndUtc)
            .ToList();
        var currentOverdue = currentDueLoans.Count(l => WasOrIsOverdue(l.Status, l.DueDate, l.ReturnDate, now));
        var prevOverdue = dueLoans.Count(l => l.DueDate >= window.PreviousStartUtc
            && l.DueDate < window.PreviousEndUtc
            && WasOrIsOverdue(l.Status, l.DueDate, l.ReturnDate, now));

        var paidFines = await db.Fines
            .AsNoTracking()
            .Where(f => f.Status == FineStatus.Paid
                && f.PaidAt >= window.PreviousStartUtc
                && f.PaidAt < window.CurrentEndUtc)
            .Select(f => new { PaidAt = f.PaidAt!.Value, f.Amount })
            .ToListAsync(ct);

        var currentPaidFines = paidFines
            .Where(f => f.PaidAt >= window.CurrentStartUtc && f.PaidAt < window.CurrentEndUtc)
            .Select(f => (f.PaidAt, f.Amount))
            .ToList();
        var currentFineRevenue = currentPaidFines.Sum(f => f.Amount);
        var prevFineRevenue = paidFines
            .Where(f => f.PaidAt >= window.PreviousStartUtc && f.PaidAt < window.PreviousEndUtc)
            .Sum(f => f.Amount);

        var borrowsKpi = new KpiDto { Current = currentBorrows, Previous = prevBorrows };
        var overdueKpi = new KpiDto { Current = currentOverdue, Previous = prevOverdue };
        var fineRevenueKpi = new KpiDto { Current = currentFineRevenue, Previous = prevFineRevenue };

        // UC-14 [E1]: kỳ hiện tại không có dữ liệu thì KPI = 0 và các danh sách trả rỗng.
        var hasCurrentData = currentBorrows > 0
            || currentReturnDates.Count > 0
            || currentOverdue > 0
            || currentPaidFines.Count > 0;

        if (!hasCurrentData)
        {
            return new ReportSummaryDto
            {
                Range = query.Range,
                Borrows = borrowsKpi,
                OverdueBooks = overdueKpi,
                FineRevenue = fineRevenueKpi,
                BorrowReturnTrend = [],
                TopBooks = [],
                OverdueLoans = [],
                FineRevenueTrend = []
            };
        }

        var borrowReturnTrend = MonthlyTrendAggregator.BuildBorrowReturnTrend(
            window.Months,
            currentBorrowDates,
            currentReturnDates);

        var fineRevenueTrend = MonthlyTrendAggregator.BuildFineRevenueTrend(
            window.Months,
            currentPaidFines);

        var openOverdueIds = currentDueLoans
            .Where(l => l.Status != LoanStatus.Returned && (l.Status == LoanStatus.Overdue || LoanRules.IsOverdue(l.DueDate, now)))
            .OrderBy(l => l.DueDate)
            .ThenBy(l => l.LoanId)
            .Select(l => IdConversion.ToContract(l.LoanId))
            .ToList();

        var overdueLoans = await loanQueries.GetByIdsAsync(openOverdueIds, ct);
        var topBooks = await GetTopBooksAsync(window.CurrentStartUtc, window.CurrentEndUtc, ct);

        return new ReportSummaryDto
        {
            Range = query.Range,
            Borrows = borrowsKpi,
            OverdueBooks = overdueKpi,
            FineRevenue = fineRevenueKpi,
            BorrowReturnTrend = borrowReturnTrend,
            TopBooks = topBooks,
            OverdueLoans = overdueLoans,
            FineRevenueTrend = fineRevenueTrend
        };
    }

    private async Task<IReadOnlyList<TopBookDto>> GetTopBooksAsync(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct)
    {
        var grouped = await db.Loans
            .AsNoTracking()
            .Where(l => l.BorrowDate >= startUtc && l.BorrowDate < endUtc)
            .GroupBy(l => new { l.BookCopy!.BookId, l.BookCopy.Book!.Title })
            .Select(g => new
            {
                g.Key.BookId,
                g.Key.Title,
                BorrowCount = g.Count()
            })
            .OrderByDescending(x => x.BorrowCount)
            .ThenBy(x => x.Title)
            .ThenBy(x => x.BookId)
            .Take(TopBooksLimit)
            .ToListAsync(ct);

        if (grouped.Count == 0)
            return [];

        var bookIds = grouped.Select(g => g.BookId).ToArray();
        var authors = await db.BookAuthors
            .AsNoTracking()
            .Where(ba => bookIds.Contains(ba.BookId))
            .OrderBy(ba => ba.BookId)
            .ThenBy(ba => ba.AuthorOrder)
            .Select(ba => new { ba.BookId, ba.Author!.AuthorName })
            .ToListAsync(ct);

        var primaryAuthors = new Dictionary<long, string>();
        foreach (var row in authors)
            primaryAuthors.TryAdd(row.BookId, row.AuthorName);

        return grouped
            .Select(g => new TopBookDto
            {
                BookId = IdConversion.ToContract(g.BookId),
                Title = g.Title,
                AuthorName = primaryAuthors.GetValueOrDefault(g.BookId, string.Empty),
                BorrowCount = g.BorrowCount
            })
            .ToArray();
    }

    private static bool WasOrIsOverdue(
        LoanStatus status,
        DateTimeOffset dueDate,
        DateTimeOffset? returnDate,
        DateTimeOffset now)
    {
        if (status != LoanStatus.Returned)
            return status == LoanStatus.Overdue || LoanRules.IsOverdue(dueDate, now);

        return returnDate.HasValue && LoanRules.OverdueDays(dueDate, returnDate.Value) > 0;
    }
}

