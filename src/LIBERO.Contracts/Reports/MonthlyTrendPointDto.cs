namespace LIBERO.Contracts.Reports;

/// <summary>Một tháng trên biểu đồ "Xu hướng mượn trả" / "Lượt mượn theo tháng": cột = mượn, đường = đã trả.</summary>
public sealed class MonthlyTrendPointDto
{
    public required int Year { get; init; }

    /// <summary>1–12.</summary>
    public required int Month { get; init; }

    public required int BorrowedCount { get; init; }

    public required int ReturnedCount { get; init; }
}
