using LIBERO.Contracts.Loans;

namespace LIBERO.Contracts.Reports;

/// <summary>KPI và dữ liệu biểu đồ theo kỳ (UC-14, SDD "GET /api/reports/summary"). Librarian, Admin. Kỳ không có dữ liệu → KPI = 0, danh sách rỗng (UC-14 [E1]).</summary>
public sealed class ReportSummaryDto
{
    public required ReportRange Range { get; init; }

    /// <summary>Lượt mượn. Nhãn UI ghi "tháng này" nhưng kỳ do người dùng chọn — cần xác nhận cách tính.</summary>
    public required KpiDto Borrows { get; init; }

    public required KpiDto OverdueBooks { get; init; }

    public required KpiDto FineRevenue { get; init; }

    public required IReadOnlyList<MonthlyTrendPointDto> BorrowReturnTrend { get; init; }

    /// <summary>Top 5 sách mượn nhiều nhất.</summary>
    public required IReadOnlyList<TopBookDto> TopBooks { get; init; }

    /// <summary>Bảng "Sách quá hạn". Có phân trang hay không chưa được tài liệu quy định.</summary>
    public required IReadOnlyList<LoanDto> OverdueLoans { get; init; }

    public required IReadOnlyList<MonthlyFinePointDto> FineRevenueTrend { get; init; }
}
