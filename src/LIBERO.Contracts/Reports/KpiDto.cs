namespace LIBERO.Contracts.Reports;

/// <summary>Một thẻ KPI kèm so sánh kỳ trước (UC-14 bước 5, FR-RPT-03). Dùng decimal cho cả số đếm lẫn tiền (VNĐ).</summary>
public sealed class KpiDto
{
    public required decimal Current { get; init; }

    /// <summary>Giá trị kỳ trước; client tự tính phần trăm thay đổi.</summary>
    public required decimal Previous { get; init; }
}
