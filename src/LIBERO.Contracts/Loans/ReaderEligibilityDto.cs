namespace LIBERO.Contracts.Loans;

/// <summary>
/// Kết quả "Kiểm tra thẻ" khi đủ điều kiện mượn (UC-10 bước 3, SDD SD-05: 200 {họ tên, đang mượn x/5, nợ phạt}).
/// Không đủ điều kiện (BR-07) → 409 kèm <c>ApiError.Message</c> nêu lý do.
/// </summary>
public sealed class ReaderEligibilityDto
{
    public required string UserCode { get; init; }

    public required string FullName { get; init; }

    /// <summary>Số sách đang mượn, tính cả sách quá hạn chưa trả (BR-01).</summary>
    public required int ActiveLoanCount { get; init; }

    /// <summary>Hạn mức MaxBooks hiện hành (BR-01, cấu hình được theo BR-35).</summary>
    public required int MaxLoans { get; init; }

    /// <summary>Tổng nợ phạt chưa thu (VNĐ).</summary>
    public required decimal UnpaidFineAmount { get; init; }
}
