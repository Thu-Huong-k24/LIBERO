namespace LIBERO.Models;

/// <summary>Kỳ báo cáo (prototype: 3 tháng gần nhất, 6 tháng gần nhất, năm nay).</summary>
public enum ReportPeriod
{
    Last3Months,
    Last6Months,
    ThisYear
}

/// <summary>Số liệu một tháng, tính từ phiếu mượn: sách mượn, sách đã trả và tiền phạt ĐÃ THU trong tháng.</summary>
public sealed record MonthlyPoint(DateTime Month, int Borrowed, int Returned, decimal FinesCollected)
{
    public string Label => $"T{Month.Month}";
}

public sealed record TopBookRow(string BookId, string Title, int Loans);

public sealed record OverdueRow(string LoanId, string BookTitle, string BorrowerName, DateTime DueDate, int DaysLate, decimal Fine);

/// <summary>Báo cáo & thống kê (Admin và Thủ thư dùng chung). Mọi số liệu tính từ phiếu mượn trong kho dữ liệu mẫu.</summary>
public sealed record ReportData(
    ReportPeriod Period,
    IReadOnlyList<MonthlyPoint> Months,
    int BorrowedThisMonth,
    int BorrowedPrevMonth,
    int OverdueNow,
    decimal FinesThisMonth,
    decimal FinesPrevMonth,
    IReadOnlyList<TopBookRow> TopBooks,
    IReadOnlyList<OverdueRow> Overdue);

/// <summary>Số liệu Tổng quan của Quản trị viên.</summary>
public sealed record AdminOverview(
    int TotalUsers,
    int LockedUsers,
    int Readers,
    int Librarians,
    int Admins,
    decimal FinesThisMonth,
    int BorrowedThisMonth,
    IReadOnlyList<MonthlyPoint> Months,
    IReadOnlyList<AuditLogEntry> Recent);
