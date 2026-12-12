using LIBERO.Models;

namespace LIBERO.Services.Data;

public interface ILoanService
{
    Task<ServiceResult<PagedResult<Loan>>> GetLoansAsync(LoanQuery query, CancellationToken cancellationToken = default);

    Task<ServiceResult<LoanSummary>> GetSummaryAsync(CancellationToken cancellationToken = default);

    /// <summary>BR-07 / UC-10: độc giả hợp lệ (Active, dưới 5 cuốn, không sách quá hạn, không nợ phạt đã ghi nhận).</summary>
    Task<ServiceResult<BorrowEligibility>> GetBorrowEligibilityAsync(string memberId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quét MÃ VẠCH bản sao để mượn (UC-10): chỉ nhận mã vạch bản sao (BR-19); ISBN/mã đầu sách bị từ chối.
    /// Bản Available, hoặc bản đang giữ cho đơn ĐÃ XÁC NHẬN của chính độc giả này (BR-13), mới mượn được.
    /// </summary>
    Task<ServiceResult<ScannedCopy>> ScanCopyForBorrowAsync(string memberId, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lập phiếu mượn theo danh sách mã vạch bản sao (UC-10): kiểm tra lại toàn bộ điều kiện, mỗi bản một phiếu hạn 14 ngày,
    /// bản chuyển sang Borrowed (BR-09); bản giữ chỗ của chính độc giả hoàn tất đơn đặt giữ (BR-13).
    /// </summary>
    Task<ServiceResult<IReadOnlyList<Loan>>> CreateLoansAsync(string memberId, IReadOnlyList<string> copyBarcodes, CancellationToken cancellationToken = default);

    /// <summary>Phiếu đang mượn của bản sao theo mã vạch (hoặc mã phiếu). ISBN bị từ chối kèm hướng dẫn.</summary>
    Task<ServiceResult<Loan>> FindActiveLoanAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Thu toàn bộ khoản phạt/đền bù đã ghi nhận chưa thanh toán của độc giả bằng tiền mặt (BR-16). Trả về số tiền đã thu.</summary>
    Task<ServiceResult<decimal>> CollectFinesAsync(string memberId, CancellationToken cancellationToken = default);

    /// <summary>Trả sách và thu phạt (UC-11). feeCollected = thủ thư đã thu tiền mặt.</summary>
    Task<ServiceResult<Loan>> ReturnBookAsync(string loanId, ReturnCondition condition, bool feeCollected, CancellationToken cancellationToken = default);

    /// <summary>Gia hạn một phiếu mượn theo BR-03 (tối đa 1 lần, thêm 7 ngày, các điều kiện về tài khoản và đặt giữ).</summary>
    Task<ServiceResult> RenewAsync(string loanId, CancellationToken cancellationToken = default);

    /// <summary>Kiểm tra trước từng phiếu đang mượn của độc giả có gia hạn được không (Success = được; Message = lý do nếu không).</summary>
    Task<ServiceResult<IReadOnlyDictionary<string, ServiceResult>>> GetRenewalChecksAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Danh sách khoản phạt đã ghi nhận của độc giả đang đăng nhập (tách riêng từng khoản thay vì gộp theo phiếu).</summary>
    Task<ServiceResult<IReadOnlyList<FineItem>>> GetMyFinesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Số sách tối đa được mượn đồng thời theo cấu hình hiện hành.</summary>
    Task<ServiceResult<int>> GetMaxActiveLoansAsync(CancellationToken cancellationToken = default);
}
