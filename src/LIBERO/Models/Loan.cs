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
    public DateTime DueDate { get; init; }
    public DateTime? ReturnDate { get; init; }

    /// <summary>Tiền phạt (VND); 5.000 ₫ mỗi ngày quá hạn.</summary>
    public decimal Fine { get; init; }

    public LoanStatus Status { get; init; }
}
