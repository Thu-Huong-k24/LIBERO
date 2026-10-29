using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockLoanService : ILoanService
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public async Task<PagedResult<Loan>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.Loans
            .Where(l => TextSearch.MatchesAny(query.Keyword, l.Id, l.BookTitle, l.BorrowerName, l.BorrowerId))
            .Where(l => query.Status == null || l.Status == query.Status)
            .OrderByDescending(l => l.BorrowDate)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResult<Loan>(items, filtered.Count, page, pageSize);
    }

    public async Task<LoanSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);
        var loans = MockDataSeed.Loans;
        return new LoanSummary(
            loans.Count(l => l.Status == LoanStatus.Borrowing),
            loans.Count(l => l.Status == LoanStatus.Overdue),
            loans.Sum(l => l.Fine));
    }
}
