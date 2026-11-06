namespace LIBERO.Models;

/// <summary>Một phiếu mượn sách (mượn một đầu sách).</summary>
public sealed class Loan
{
    public required string Id { get; init; }
    public required string BookId { get; init; }
    public required string BookTitle { get; init; }
    public required string BorrowerId { get; init; }
    public required string BorrowerName { get; init; }
    public DateTime BorrowDate { get; init; }
    public DateTime DueDate { get; set; }
    public DateTime? ReturnDate { get; set; }

    /// <summary>Tiền phạt (VND); 5.000 ₫ mỗi ngày quá hạn.</summary>
    /// <summary>
    /// Tiền phạt (VND). Phân biệt hai loại:
    /// - Phiếu CHƯA trả (Status = Overdue): khoản TẠM TÍNH, tăng theo ngày quá hạn, chưa phải nợ đã ghi nhận;
    /// - Phiếu ĐÃ trả (ReturnDate != null): khoản ĐÃ GHI NHẬN khi trả sách; còn nợ nếu IsFinePaid = false.
    /// Chỉ khoản đã ghi nhận mà chưa thanh toán mới khóa mượn mới / đặt giữ / gia hạn (BR-05).
    /// </summary>
    public decimal Fine { get; set; }

    public LoanStatus Status { get; set; }

    /// <summary>Đầu sách của phiếu (để hiển thị bìa, tác giả).</summary>
    public Book? Book { get; init; }

    /// <summary>Số lần đã gia hạn (BR-03: tối đa 1).</summary>
    public int RenewalCount { get; set; }

    /// <summary>Tiền phạt đã thu bằng tiền mặt tại quầy (BR-05).</summary>
    public bool IsFinePaid { get; set; }

    /// <summary>Tình trạng sách khi trả (null nếu chưa trả hoặc dữ liệu cũ không ghi nhận).</summary>
    public ReturnCondition? ReturnCondition { get; set; }

    /// <summary>Số ngày còn lại đến hạn trả (âm nếu đã quá hạn), tính theo <paramref name="today"/>.</summary>
    public int DaysUntilDue(DateTime today) => (DueDate.Date - today.Date).Days;

    public LoanDisplayStatus GetDisplayStatus(DateTime today)
    {
        if (Status == LoanStatus.Returned)
        {
            return LoanDisplayStatus.Returned;
        }

        if (Status == LoanStatus.Overdue)
        {
            return LoanDisplayStatus.Overdue;
        }

        return DaysUntilDue(today) <= LoanPolicy.DueSoonDays ? LoanDisplayStatus.DueSoon : LoanDisplayStatus.Borrowing;
    }
}
