namespace LIBERO.Contracts.Reports;

/// <summary>Một tháng trên biểu đồ "Doanh thu phạt" (FR-RPT-04). Chỉ tính phạt đã thu (Paid).</summary>
public sealed class MonthlyFinePointDto
{
    public required int Year { get; init; }

    /// <summary>1–12.</summary>
    public required int Month { get; init; }

    public required decimal Amount { get; init; }
}
