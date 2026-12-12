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
        if (dto is null
            || dto.Borrows is null
            || dto.OverdueBooks is null
            || dto.FineRevenue is null
            || dto.BorrowReturnTrend is null
            || dto.FineRevenueTrend is null
            || dto.TopBooks is null
            || dto.OverdueLoans is null)
        {
            return ServiceResult<ReportData>.Fail(InvalidResponseMessage);
        }

        if (!TryToInt(dto.Borrows.Current, out var borrowedCurrent)
            || !TryToInt(dto.Borrows.Previous, out var borrowedPrevious)
            || !TryToInt(dto.OverdueBooks.Current, out var overdueCurrent))
        {
            return ServiceResult<ReportData>.Fail(InvalidResponseMessage);
        }

        var mergedMonths = MergeMonthlyTrends(dto.BorrowReturnTrend, dto.FineRevenueTrend);
        if (mergedMonths is null)
            return ServiceResult<ReportData>.Fail(InvalidResponseMessage);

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
            mergedMonths,
            borrowedCurrent,
            borrowedPrevious,
            overdueCurrent,
            dto.FineRevenue.Current,
            dto.FineRevenue.Previous,
            topBooks,
            overdue));
    }

    public async Task<ServiceResult<AdminOverview>> GetAdminOverviewAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.GetAsync<DashboardDto>(DashboardPath, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<AdminOverview>();

        var dto = result.Value;
        if (dto is null
            || dto.Role != ContractRole.Admin
            || dto.Admin is not { MonthlyTrend: not null, RecentActivity: not null } admin)
        {
            return ServiceResult<AdminOverview>.Fail(InvalidResponseMessage);
        }

        var months = MapAdminTrend(admin.MonthlyTrend);
        if (months is null)
            return ServiceResult<AdminOverview>.Fail(InvalidResponseMessage);

        // AdminDashboardDto không tách số lượng theo từng vai trò; gọi 3 request pageSize=1 song song để điền UsersDetail.
        var readersTask = api.GetAsync<ContractPagedUsers>("api/admin/users?page=1&pageSize=1&role=Reader", cancellationToken);
        var librariansTask = api.GetAsync<ContractPagedUsers>("api/admin/users?page=1&pageSize=1&role=Librarian", cancellationToken);
        var adminsTask = api.GetAsync<ContractPagedUsers>("api/admin/users?page=1&pageSize=1&role=Admin", cancellationToken);
        await Task.WhenAll(readersTask, librariansTask, adminsTask);

        foreach (var task in new[] { readersTask, librariansTask, adminsTask })
        {
            var countResult = task.Result;
            if (!countResult.IsSuccess)
                return countResult.Failure!.ToServiceResult<AdminOverview>();
            if (countResult.Value is null)
                return ServiceResult<AdminOverview>.Fail(InvalidResponseMessage);
        }

        var recent = admin.RecentActivity
            .Select(ApiAuditLogService.Map)
            .ToList();

        return ServiceResult<AdminOverview>.Ok(new AdminOverview(
            admin.UserCount,
            admin.LockedUserCount,
            readersTask.Result.Value!.TotalCount,
            librariansTask.Result.Value!.TotalCount,
            adminsTask.Result.Value!.TotalCount,
            admin.FinesCollectedThisMonth,
            admin.BorrowsThisMonth,
            months,
            recent));
    }

    private static ReportRange MapRange(ReportPeriod period) => period switch
    {
        ReportPeriod.Last3Months => ReportRange.Last3Months,
        ReportPeriod.Last6Months => ReportRange.Last6Months,
        ReportPeriod.ThisYear => ReportRange.ThisYear,
        _ => throw new ArgumentOutOfRangeException(nameof(period), period, null)
    };

    private static bool TryToInt(decimal value, out int result)
    {
        if (decimal.Truncate(value) == value && value is >= int.MinValue and <= int.MaxValue)
        {
            result = (int)value;
            return true;
        }

        result = 0;
        return false;
    }

    private static bool IsValidYearMonth(int year, int month)
        => year is >= 1 and <= 9999 && month is >= 1 and <= 12;

    private static IReadOnlyList<MonthlyPoint>? MergeMonthlyTrends(
        IReadOnlyList<MonthlyTrendPointDto> borrowReturnTrend,
        IReadOnlyList<MonthlyFinePointDto> fineRevenueTrend)
    {
        var buckets = new SortedDictionary<(int Year, int Month), (int Borrowed, int Returned, decimal Fines)>();

        foreach (var point in borrowReturnTrend)
        {
            if (point is null || !IsValidYearMonth(point.Year, point.Month))
                return null;

            var key = (point.Year, point.Month);
            buckets.TryGetValue(key, out var existing);
            buckets[key] = (existing.Borrowed + point.BorrowedCount, existing.Returned + point.ReturnedCount, existing.Fines);
        }

        foreach (var point in fineRevenueTrend)
        {
            if (point is null || !IsValidYearMonth(point.Year, point.Month))
                return null;

            var key = (point.Year, point.Month);
            buckets.TryGetValue(key, out var existing);
            buckets[key] = (existing.Borrowed, existing.Returned, existing.Fines + point.Amount);
        }

        return buckets
            .Select(kv => new MonthlyPoint(new DateTime(kv.Key.Year, kv.Key.Month, 1), kv.Value.Borrowed, kv.Value.Returned, kv.Value.Fines))
            .ToList();
    }

    private static IReadOnlyList<MonthlyPoint>? MapAdminTrend(IReadOnlyList<MonthlyTrendPointDto> trend)
    {
        var list = new List<MonthlyPoint>(trend.Count);
        foreach (var point in trend)
        {
            if (point is null || !IsValidYearMonth(point.Year, point.Month))
                return null;

            list.Add(new MonthlyPoint(new DateTime(point.Year, point.Month, 1), point.BorrowedCount, point.ReturnedCount, 0m));
        }

        return list;
    }
}

