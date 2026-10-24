namespace LIBERO.Contracts.Loans;

/// <summary>Một khoản phạt (UC-19 tab "Tiền phạt": mã, lý do, số tiền, trạng thái; UC-11 biên nhận).</summary>
public sealed class FineDto
{
    public required int FineId { get; init; }

    /// <summary>Mã phiếu mượn; prototype dùng làm mã khoản phạt hiển thị ("TX-2401").</summary>
    public required string LoanCode { get; init; }

    /// <summary>Độc giả bị phạt. Có giá trị ở danh sách của thủ thư (GET /api/fines); có thể bỏ trống ở "tiền phạt của tôi".</summary>
    public string? ReaderUserCode { get; init; }

    public string? ReaderName { get; init; }

    public required FineType FineType { get; init; }

    /// <summary>Số ngày trễ, chỉ có với phạt quá hạn.</summary>
    public int? OverdueDays { get; init; }

    /// <summary>Số tiền VNĐ, &gt; 0 (BR-40).</summary>
    public required decimal Amount { get; init; }

    public required string Reason { get; init; }

    public required FineStatus Status { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? PaidAt { get; init; }
}
