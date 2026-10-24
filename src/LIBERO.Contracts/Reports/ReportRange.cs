using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Reports;

/// <summary>Kỳ báo cáo (UC-14 bước 3, SCR-17): 3 tháng gần nhất, 6 tháng gần nhất, Năm nay.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ReportRange
{
    Last3Months,
    Last6Months,
    ThisYear
}
