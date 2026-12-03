using System.Globalization;
using System.IO;
using System.Text;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class CsvReportExportService : IReportExportService
{
    public async Task<ServiceResult> ExportCsvAsync(ReportData report, string path, CancellationToken cancellationToken = default)
    {
        try
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("BÁO CÁO LIBERO");
            sb.AppendLine($"Kỳ báo cáo,{report.Period}");
            sb.AppendLine($"Lượt mượn tháng này,{report.BorrowedThisMonth.ToString(inv)}");
            sb.AppendLine($"Sách quá hạn,{report.OverdueNow.ToString(inv)}");
            sb.AppendLine($"Tiền phạt đã thu tháng này (₫),{report.FinesThisMonth.ToString("0", inv)}");
            sb.AppendLine();
            sb.AppendLine("Tháng,Sách mượn,Sách đã trả,Tiền phạt đã thu (₫)");
            foreach (var m in report.Months)
            {
                sb.AppendLine($"{m.Month:MM/yyyy},{m.Borrowed.ToString(inv)},{m.Returned.ToString(inv)},{m.FinesCollected.ToString("0", inv)}");
            }

            sb.AppendLine();
            sb.AppendLine("Top sách mượn nhiều,Số lượt");
            foreach (var b in report.TopBooks)
            {
                sb.AppendLine($"{Escape(b.Title)},{b.Loans.ToString(inv)}");
            }

            sb.AppendLine();
            sb.AppendLine("Mã phiếu,Sách,Độc giả,Hạn trả,Ngày trễ,Phạt tạm tính (₫)");
            foreach (var o in report.Overdue)
            {
                sb.AppendLine($"{o.LoanId},{Escape(o.BookTitle)},{Escape(o.BorrowerName)},{o.DueDate:dd/MM/yyyy},{o.DaysLate.ToString(inv)},{o.Fine.ToString("0", inv)}");
            }

            await File.WriteAllTextAsync(path, sb.ToString(), new UTF8Encoding(true), cancellationToken);
            LIBERO.Data.Mock.MockDataSeed.Audit(AuditCategory.Inventory, "Xuất báo cáo", "Báo cáo", "Xuất CSV báo cáo mượn trả.");
            return ServiceResult.Ok("Đã xuất báo cáo ra file CSV.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult.Fail("Không ghi được file: " + ex.Message);
        }
    }

    private static string Escape(string value)
        => value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
}
