namespace LIBERO.Models;

/// <summary>Một phiếu mượn sách (mượn một đầu sách).</summary>
public sealed class Loan
{
    public required string Id { get; init; }
    public string LoanCode { get; init; } = string.Empty;
    public required string BookId { get; init; }
    public required string BookTitle { get; init; }
    public required string BorrowerId { get; init; }
    public required string BorrowerName { get; init; }
    /// <summary>Mã vạch của bản sao được mượn (BR-19). Rỗng chỉ với dữ liệu cũ không có bản sao.</summary>
    public string CopyBarcode { get; set; } = string.Empty;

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

    /// <summary>
    /// Số ngày quá hạn do máy chủ tính theo ngày lịch Asia/Ho_Chi_Minh (D-05) cho phiếu chưa trả; null với dữ liệu mock.
    /// Khi có giá trị, <see cref="Fine"/> là tiền phạt tạm tính của máy chủ và giao diện dùng hai số này thay vì tự tính lại
    /// (công thức nghiệp vụ chỉ có một nguồn, CLAUDE.md §2).
    /// </summary>
    public int? OverdueDaysFromServer { get; set; }

    public LoanStatus Status { get; set; }

    /// <summary>Đầu sách của phiếu (để hiển thị bìa, tác giả).</summary>
    public Book? Book { get; init; }

    /// <summary>Số lần đã gia hạn (BR-03: tối đa 1).</summary>
    public int RenewalCount { get; set; }

    /// <summary>Mức phạt/ngày và phí xử lý tại thời điểm lập phiếu (BR-35: đổi cấu hình không áp ngược).</summary>
    public decimal FinePerDay { get; set; } = 5000;

    public decimal ProcessingFee { get; set; } = 20000;

    /// <summary>Tiền phạt đã thu bằng tiền mặt tại quầy (BR-05).</summary>
    public bool IsFinePaid { get; set; }

    /// <summary>Thời điểm và thủ thư thu tiền phạt (BR-16); null nếu chưa thu.</summary>
    public DateTime? FinePaidAt { get; set; }

    public string? FineCollectedBy { get; set; }

    /// <summary>Khoản phạt/đền bù đã ghi nhận (phiếu đã trả) nhưng chưa thu.</summary>
    public bool HasUnpaidRecordedFine => ReturnDate != null && Fine > 0 && !IsFinePaid;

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

/// <summary>Một khoản phạt hiển thị trong tab Tiền phạt của độc giả (tách riêng theo từng khoản thay vì gộp theo phiếu).</summary>
public sealed class FineItem
{
    public required string Id { get; init; }
    public required string LoanId { get; init; }
    public string LoanCode { get; init; } = string.Empty;
    public string BookId { get; init; } = string.Empty;
    public string BookTitle { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public bool IsPaid { get; init; }
    public bool IsProvisional { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? PaidAt { get; init; }
    public Book? Book { get; init; }
}
