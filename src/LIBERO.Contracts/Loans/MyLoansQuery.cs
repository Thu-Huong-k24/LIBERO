using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Loans;

/// <summary>Danh sách phiếu mượn của chính độc giả (UC-19). UserId lấy từ token, không gửi từ client.</summary>
public sealed class MyLoansQuery : PagedQuery
{
    /// <summary>true = chỉ phiếu chưa trả (tab "Đang mượn"); false = cả lịch sử (tab "Lịch sử").</summary>
    public bool OnlyActive { get; set; }
}
