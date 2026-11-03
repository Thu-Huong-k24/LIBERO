namespace LIBERO.Models;

/// <summary>Trạng thái hiển thị của phiếu mượn, tính theo hạn trả so với ngày hiện tại.</summary>
public enum LoanDisplayStatus
{
    Borrowing,
    DueSoon,
    Overdue,
    Returned
}
