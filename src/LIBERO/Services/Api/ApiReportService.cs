using LIBERO.Contracts.Dashboard;
using LIBERO.Contracts.Reports;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractPagedUsers = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Users.AdminUserDto>;
using ContractRole = LIBERO.Contracts.Users.UserRole;

namespace LIBERO.Services.Api;

/// <summary>
/// BE-307 (nối UI): báo cáo theo kỳ (<c>GET /api/reports/summary</c>, CONTRACT_MAPPING #40) và tổng quan quản trị
/// (<c>GET /api/dashboard</c>, #39, kèm đếm theo vai trò từ <c>GET /api/admin/users</c>). Bật bằng cờ <c>Api:UseReports</c>.
/// </summary>
public sealed class ApiReportService(ApiClient api) : IReportService
{
    public const string DashboardPath = "api/dashboard";
    public const string SummaryPath = "api/reports/summary";
    public const string InvalidResponseMessage = "Máy chủ trả về dữ liệu báo cáo không hợp lệ. Vui lòng thử lại.";

    public async Task<ServiceResult<ReportData>> GetReportAsync(ReportPeriod period, CancellationToken cancellationToken = default)
    {
        var range = MapRange(period);
        var result = await api.GetAsync<ReportSummaryDto>($"{SummaryPath}?range={range}", cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<ReportData>();

        var dto = result.Value;
        if (dto?.Borrows is null
            || dto.OverdueBooks is null
            || dto.FineRevenue is null
            || dto.BorrowReturnTrend is null
            || dto.FineRevenueTrend is null
            || dto.TopBooks is null
            || dto.OverdueLoans is null)
        {
            return ServiceResult<ReportData>.Fail(InvalidResponseMessage);
        }

        var months = MergeMonthlyPoints(dto.BorrowReturnTrend, dto.FineRevenueTrend);
        var topBooks = dto.TopBooks
            .Select(b => new TopBookRow(ApiIds.ToUi(b.BookId), b.Title, b.BorrowCount))
            .ToList();
        var overdue = dto.OverdueLoans
            .Select(l => new OverdueRow(
                string.IsNullOrWhiteSpace(l.LoanCode) ? ApiIds.ToUi(l.LoanId) : l.LoanCode,
                l.BookTitle,
                l.ReaderName,
                l.DueDate.LocalDateTime,
                l.OverdueDays,
                l.FineAmount))
            .ToList();

        return ServiceResult<ReportData>.Ok(new ReportData(
            period,
            months,
            ToCount(dto.Borrows.Current),
            ToCount(dto.Borrows.Previous),
            ToCount(dto.OverdueBooks.Current),
            dto.FineRevenue.Current,
            dto.FineRevenue.Previous,
            topBooks,
            overdue));
    }

    public async Task<ServiceResult<AdminOverview>> GetAdminOverviewAsync(CancellationToken cancellationToken = default)
    {
        var dashboardResult = await api.GetAsync<DashboardDto>(DashboardPath, cancellationToken);
        if (!dashboardResult.IsSuccess)
            return dashboardResult.Failure!.ToServiceResult<AdminOverview>();

        var admin = dashboardResult.Value?.Admin;
        if (admin is null)
            return ServiceResult<AdminOverview>.Fail(InvalidResponseMessage);

        var readersTask = FetchRoleCountAsync(ContractRole.Reader, cancellationToken);
        var librariansTask = FetchRoleCountAsync(ContractRole.Librarian, cancellationToken);
        var adminsTask = FetchRoleCountAsync(ContractRole.Admin, cancellationToken);
        await Task.WhenAll(readersTask, librariansTask, adminsTask);

        var (readers, readersErr) = readersTask.Result;
        var (librarians, librariansErr) = librariansTask.Result;
        var (admins, adminsErr) = adminsTask.Result;
        if ((readersErr ?? librariansErr ?? adminsErr) is { } roleErr)
            return roleErr;

        var months = (admin.MonthlyTrend ?? [])
            .OrderBy(m => m.Year)
            .ThenBy(m => m.Month)
            .Select(m => new MonthlyPoint(new DateTime(m.Year, m.Month, 1), m.BorrowedCount, m.ReturnedCount, 0m))
            .ToList();

        var recent = (admin.RecentActivity ?? [])
            .Select(ApiAuditLogService.Map)
            .ToList();

        return ServiceResult<AdminOverview>.Ok(new AdminOverview(
            admin.UserCount,
            admin.LockedUserCount,
            readers,
            librarians,
            admins,
            admin.FinesCollectedThisMonth,
            admin.BorrowsThisMonth,
            months,
            recent));
    }

    private async Task<(int Count, ServiceResult<AdminOverview>? Error)> FetchRoleCountAsync(ContractRole role, CancellationToken ct)
    {
        var result = await api.GetAsync<ContractPagedUsers>($"api/admin/users?page=1&pageSize=1&role={role}", ct);
        if (!result.IsSuccess)
            return (0, result.Failure!.ToServiceResult<AdminOverview>());

        return result.Value is null
            ? (0, ServiceResult<AdminOverview>.Fail(InvalidResponseMessage))
            : (result.Value.TotalCount, null);
    }

    private static IReadOnlyList<MonthlyPoint> MergeMonthlyPoints(
        IReadOnlyList<MonthlyTrendPointDto> borrowReturnTrend,
        IReadOnlyList<MonthlyFinePointDto> fineRevenueTrend)
    {
        var borrowMap = new Dictionary<(int Year, int Month), (int Borrowed, int Returned)>();
        foreach (var point in borrowReturnTrend)
            borrowMap[(point.Year, point.Month)] = (point.BorrowedCount, point.ReturnedCount);

        var fineMap = new Dictionary<(int Year, int Month), decimal>();
        foreach (var point in fineRevenueTrend)
            fineMap[(point.Year, point.Month)] = point.Amount;

        var keys = borrowMap.Keys.Union(fineMap.Keys)
            .OrderBy(k => k.Year)
            .ThenBy(k => k.Month)
            .ToList();

        var points = new List<MonthlyPoint>(keys.Count);
        foreach (var key in keys)
        {
            var (borrowed, returned) = borrowMap.GetValueOrDefault(key);
            var fines = fineMap.GetValueOrDefault(key);
            points.Add(new MonthlyPoint(new DateTime(key.Year, key.Month, 1), borrowed, returned, fines));
        }

        return points;
    }

    private static int ToCount(decimal value) => decimal.ToInt32(decimal.Truncate(value));

    private static ReportRange MapRange(ReportPeriod period) => period switch
    {
        ReportPeriod.Last3Months => ReportRange.Last3Months,
        ReportPeriod.Last6Months => ReportRange.Last6Months,
        ReportPeriod.ThisYear => ReportRange.ThisYear,
        _ => throw new ArgumentOutOfRangeException(nameof(period), period, "Kỳ báo cáo không hợp lệ.")
    };
}
