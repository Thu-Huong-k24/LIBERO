using LIBERO.Api.Persistence;
using LIBERO.Contracts.Loans;

namespace LIBERO.Api.Loans;

/// <summary>
/// Bản ghi phiếu mượn mà logic mượn cần (mỗi phiếu một bản sao, SDD Loans). Phần DB ánh xạ từ entity EF.
/// </summary>
public sealed class LoanRecord
{
    public int LoanId { get; set; }

    /// <summary>Mã hiển thị TX-xxxx.</summary>
    public required string Code { get; init; }

    public required int ReaderId { get; init; }
    public required int BookCopyId { get; init; }
    public required int BookId { get; init; }

    /// <summary>Thủ thư lập phiếu (từ JWT); null khi không xác định (dữ liệu cũ, hoặc logic chạy ngoài một request).</summary>
    public int? LibrarianId { get; init; }

    /// <summary>
    /// Đơn đặt giữ đã được hoàn tất bởi phiếu này (BR-13, D-03); null khi mượn tại quầy từ bản Available.
    /// Bản DB có khóa ngoại composite <c>fk_loans_reservation_match</c>: đơn phải cùng độc giả và cùng bản sao.
    /// </summary>
    public int? ReservationId { get; init; }

    public required DateTimeOffset BorrowDate { get; init; }

    /// <summary>BR-02: BorrowDate + LoanDays (chốt theo LoanDays lúc mượn, BR-35 không hồi tố). Cập nhật +7 ngày khi gia hạn (BR-03).</summary>
    public required DateTimeOffset DueDate { get; set; }

    public int RenewCount { get; set; }
    public LoanStatus Status { get; set; } = LoanStatus.Borrowed;
    public DateTimeOffset? ReturnDate { get; set; }
    public ReturnCondition? ReturnCondition { get; set; }
}

/// <summary>Khoản phạt phát sinh khi trả sách (BR-05, BR-06, BR-16).</summary>
public sealed class FineRecord
{
    public int FineId { get; set; }
    public required int LoanId { get; init; }
    public required string LoanCode { get; init; }
    public required int ReaderId { get; init; }
    public required FineType FineType { get; init; }
    public required int OverdueDays { get; init; }
    public required decimal Amount { get; init; }
    public required string Reason { get; init; }
    public FineStatus Status { get; set; } = FineStatus.Unpaid;
    public required DateTimeOffset AssessedAt { get; init; }
    public DateTimeOffset? PaidAt { get; set; }
    public int? CollectedBy { get; set; }
    public string? PaymentMethod { get; set; }
}

/// <summary>Kết quả "Kiểm tra thẻ" khi đủ điều kiện mượn (UC-10 bước 3, BR-12).</summary>
/// <param name="ActiveLoanCount">Số sách đang mượn, tính cả sách quá hạn chưa trả (BR-01).</param>
/// <param name="MaxLoans">MaxBooks hiện hành (BR-35).</param>
public sealed record BorrowerEligibility(ReaderRecord Reader, int ActiveLoanCount, int MaxLoans)
{
    /// <summary>BR-12: số cuốn còn được thêm vào phiếu tạm (phiếu tạm đang trống).</summary>
    public int MaximumAdditionalBooks => Math.Max(0, MaxLoans - ActiveLoanCount);
}

/// <summary>Thông tin tạm tính khi quét barcode sách trả (FR-DESK-04, BR-06, BR-17).</summary>
public sealed record LoanReturnPreview(
    LoanRecord Loan,
    LoanStatus EffectiveStatus,
    int OverdueDays,
    decimal ProvisionalFine,
    decimal BookPrice,
    decimal CompensationAmount);

/// <summary>Kết quả trả sách thành công (FR-DESK-05/06, BR-05, BR-06, BR-16, BR-18).</summary>
public sealed record ReturnLoanOutcome(
    LoanRecord Loan,
    int OverdueDays,
    decimal TotalFine,
    IReadOnlyList<FineRecord> Fines);
