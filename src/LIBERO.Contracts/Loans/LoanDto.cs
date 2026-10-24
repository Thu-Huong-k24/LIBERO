namespace LIBERO.Contracts.Loans;

/// <summary>
/// Một phiếu mượn (mỗi phiếu ứng với một bản sao — SDD Loans). Dùng cho "đang mượn", lịch sử,
/// kết quả mượn/trả/gia hạn và tra cứu phiếu theo barcode.
/// </summary>
public sealed class LoanDto
{
    public required int LoanId { get; init; }

    /// <summary>Mã hiển thị, ví dụ "TX-2401".</summary>
    public required string LoanCode { get; init; }

    public required string ReaderUserCode { get; init; }

    public required string ReaderName { get; init; }

    public required int BookCopyId { get; init; }

    public required string Barcode { get; init; }

    public required int BookId { get; init; }

    public required string BookTitle { get; init; }

    public required string Isbn { get; init; }

    public string? CoverImageUrl { get; init; }

    public required DateTimeOffset BorrowDate { get; init; }

    /// <summary>Hạn trả = BorrowDate + 14 ngày (BR-02), +7 ngày nếu đã gia hạn (BR-03).</summary>
    public required DateTimeOffset DueDate { get; init; }

    public DateTimeOffset? ReturnDate { get; init; }

    /// <summary>Số lần đã gia hạn, 0 hoặc 1 (BR-03, BR-40).</summary>
    public required int RenewCount { get; init; }

    public required LoanStatus Status { get; init; }

    /// <summary>Có giá trị sau khi trả sách.</summary>
    public ReturnCondition? ReturnCondition { get; init; }

    /// <summary>Số ngày lịch trễ so với DueDate; 0 nếu không trễ (BR-17).</summary>
    public required int OverdueDays { get; init; }

    /// <summary>
    /// Tiền phạt quá hạn. Phiếu chưa trả: phạt tạm tính = OverdueDays × FineRate (BR-17).
    /// Phiếu đã trả: tiền phạt đã ghi nhận. ĐỀ XUẤT — cách gộp hai ý nghĩa này chờ xác nhận.
    /// </summary>
    public required decimal FineAmount { get; init; }

    /// <summary>
    /// Nút "Gia hạn" có được bật không (BR-03 điều kiện 1–4). Server tính vì điều kiện 4
    /// (có người khác đặt giữ) client không biết.
    /// </summary>
    public required bool CanRenew { get; init; }
}
