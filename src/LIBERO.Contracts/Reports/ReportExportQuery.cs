namespace LIBERO.Contracts.Reports;

/// <summary>
/// Xuất báo cáo (UC-14 bước 6, SDD "GET /api/reports/export"). Phản hồi là file tải xuống (không phải JSON):
/// <c>Content-Disposition: attachment</c>. Lỗi tạo file → ApiError, cho phép thử lại (UC-14 [E2]).
/// </summary>
public sealed class ReportExportQuery
{
    public ReportExportFormat Format { get; set; } = ReportExportFormat.Pdf;

    /// <summary>"Phạm vi" của hộp thoại xuất — đang hiểu là kỳ báo cáo; cần xác nhận.</summary>
    public ReportRange Range { get; set; } = ReportRange.Last6Months;

    // "Nội dung" (UC-14 bước 6): Biểu đồ, Sách quá hạn, Doanh thu phạt, Top sách.
    public bool IncludeCharts { get; set; } = true;

    public bool IncludeOverdueBooks { get; set; } = true;

    public bool IncludeFineRevenue { get; set; } = true;

    public bool IncludeTopBooks { get; set; } = true;
}
