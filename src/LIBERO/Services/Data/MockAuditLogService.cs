using LIBERO.Data.Mock;
using LIBERO.Helpers;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class MockAuditLogService : IAuditLogService, IDataSourceInfo
{
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(150);

    public string? SourceNote => "Dữ liệu hiện là dữ liệu mẫu trong bộ nhớ, sẽ mất khi đóng ứng dụng.";

    public async Task<ServiceResult<PagedResult<AuditLogEntry>>> GetEntriesAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latency, cancellationToken);

        var filtered = MockDataSeed.AuditLog
            .Where(e => TextSearch.MatchesAny(query.Keyword, e.ActorId, e.ActorName, e.Action, e.Target, e.Detail))
            .Where(e => query.Category == null || e.Category == query.Category)
            .Where(e => query.SuccessOnly == null || e.Success == query.SuccessOnly)
            .OrderByDescending(e => e.Time)
            .ThenByDescending(e => e.Id)
            .ToList();

        var pageSize = Math.Max(1, query.PageSize);
        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var page = Math.Clamp(query.Page, 1, pageCount);
        return ServiceResult<PagedResult<AuditLogEntry>>.Ok(new PagedResult<AuditLogEntry>(filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList(), filtered.Count, page, pageSize));
    }
}
