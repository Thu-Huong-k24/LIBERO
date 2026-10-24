namespace LIBERO.Contracts.Reports;

/// <summary>Tham số GET /api/reports/summary (UC-14 bước 4: <c>?range=...</c>).</summary>
public sealed class ReportSummaryQuery
{
    public ReportRange Range { get; set; } = ReportRange.Last6Months;
}
