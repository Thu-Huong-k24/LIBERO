using LIBERO.Models;

namespace LIBERO.Services.Data;

public interface ILoanService
{
    Task<PagedResult<Loan>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default);

    Task<LoanSummary> GetSummaryAsync(CancellationToken cancellationToken = default);

    /// <summary>BR-07 / UC-10: độc giả hợp lệ (Active, dưới 5 cuốn, không sách quá hạn, không nợ phạt đã ghi nhận).</summary>
    Task<BorrowEligibility> GetBorrowEligibilityAsync(string memberId, CancellationToken cancellationToken = default);

    /// <summary>Lập phiếu mượn cho độc giả (UC-10): kiểm tra lại toàn bộ điều kiện, tạo phiếu 14 ngày, trừ tồn kho (BR-09).</summary>
    Task<ServiceResult<IReadOnlyList<Loan>>> CreateLoansAsync(string memberId, IReadOnlyList<string> bookIds, CancellationToken cancellationToken = default);

    /// <summary>Phiếu đang mượn khớp mã quét (ISBN, mã sách hoặc mã phiếu). Chưa có BookCopy nên một đầu sách có thể có nhiều phiếu.</summary>
    Task<IReadOnlyList<Loan>> FindActiveLoansAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Trả sách và thu phạt (UC-11). feeCollected = thủ thư đã thu tiền mặt.</summary>
    Task<ServiceResult<Loan>> ReturnBookAsync(string loanId, ReturnCondition condition, bool feeCollected, CancellationToken cancellationToken = default);

    /// <summary>Gia hạn một phiếu mượn theo BR-03 (tối đa 1 lần, thêm 7 ngày, các điều kiện về tài khoản và đặt giữ).</summary>
    Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra trước từng phiếu đang mượn của độc giả có gia hạn được không (Success = được; Message = lý do nếu không).</summary>
    Task<IReadOnlyDictionary<string, ServiceResult>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default);
}
