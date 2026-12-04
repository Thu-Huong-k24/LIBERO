using LIBERO.Models;

namespace LIBERO.Services.Data;

/// <summary>Báo cáo và số liệu tổng quan (Admin và Thủ thư, BR-32). Mọi con số tính từ phiếu mượn, không nhập tay.</summary>
public interface IReportService
{
    Task<ServiceResult<ReportData>> GetReportAsync(ReportPeriod period, CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminOverview>> GetAdminOverviewAsync(CancellationToken cancellationToken = default);
}

/// <summary>Xuất báo cáo ra file. Hiện hỗ trợ CSV; PDF/Excel cần thư viện bên thứ ba nên chưa làm.</summary>
public interface IReportExportService
{
    Task<ServiceResult> ExportCsvAsync(ReportData report, string path, CancellationToken cancellationToken = default);
}
