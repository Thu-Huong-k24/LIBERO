namespace LIBERO.Models;

public enum LoanStatus
{
    /// <summary>Đang mượn, chưa đến hạn.</summary>
    Borrowing,

    /// <summary>Đã trả.</summary>
    Returned,

    /// <summary>Quá hạn, chưa trả.</summary>
    Overdue
}
