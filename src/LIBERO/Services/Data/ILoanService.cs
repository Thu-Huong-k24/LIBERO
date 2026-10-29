using LIBERO.Models;

namespace LIBERO.Services.Data;

public interface ILoanService
{
    Task<PagedResult<Loan>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default);

    Task<LoanSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
