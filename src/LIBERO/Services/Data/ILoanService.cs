using LIBERO.Models;

namespace LIBERO.Services.Data;

public interface ILoanService
{
    Task<PagedResult<Loan>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default);

    Task<LoanSummary> GetSummaryAsync(CancellationToken cancellationToken = default);

    /// <summary>Gia hạn một phiếu mượn theo BR-03 (tối đa 1 lần, thêm 7 ngày, các điều kiện về tài khoản và đặt giữ).</summary>
    Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra trước từng phiếu đang mượn của độc giả có gia hạn được không (Success = được; Message = lý do nếu không).</summary>
    Task<IReadOnlyDictionary<string, ServiceResult>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default);
}
