using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Reports;

namespace LIBERO.Contracts.Dashboard;

/// <summary>Tổng quan quản trị (SCR-18, FR-RPT-02).</summary>
public sealed class AdminDashboardDto
{
    public required int UserCount { get; init; }

    public required int LockedUserCount { get; init; }

    /// <summary>"Phạt thu tháng này" (VNĐ).</summary>
    public required decimal FinesCollectedThisMonth { get; init; }

    public required int BorrowsThisMonth { get; init; }

    /// <summary>Biểu đồ "Lượt mượn theo tháng" (cột mượn, đường trả).</summary>
    public required IReadOnlyList<MonthlyTrendPointDto> MonthlyTrend { get; init; }

    /// <summary>Bảng "Hoạt động gần đây" lấy từ Audit Log (Giờ, Người dùng, Hành động).</summary>
    public required IReadOnlyList<AuditLogDto> RecentActivity { get; init; }
}
