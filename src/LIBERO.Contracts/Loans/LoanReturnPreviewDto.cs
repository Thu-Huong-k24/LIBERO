namespace LIBERO.Contracts.Loans;

/// <summary>
/// Thông tin hiển thị khi quét barcode sách trả (UC-11 bước 2–3, SDD SD-06):
/// phiếu, độc giả, hạn trả, số ngày trễ, phạt. Không có phiếu → 404.
/// </summary>
public sealed class LoanReturnPreviewDto
{
    /// <summary>Phiếu đang mượn; <c>OverdueDays</c> và <c>FineAmount</c> là phạt quá hạn tạm tính (BR-17).</summary>
    public required LoanDto Loan { get; init; }

    public required decimal BookPrice { get; init; }

    /// <summary>Đền bù nếu Damaged/Lost = 100% giá sách + 20.000 VNĐ (BR-06). Server tính.</summary>
    public required decimal CompensationAmount { get; init; }
}
