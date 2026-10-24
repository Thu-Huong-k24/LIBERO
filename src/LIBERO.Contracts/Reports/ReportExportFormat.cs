using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Reports;

/// <summary>Định dạng xuất báo cáo (FR-RPT-05: PDF/Excel).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReportExportFormat
{
    Pdf,
    Excel
}
