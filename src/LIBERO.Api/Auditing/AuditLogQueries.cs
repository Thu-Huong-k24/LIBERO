using LIBERO.Api.Data;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Admin;
using LIBERO.Contracts.Common;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Auditing;

public interface IAuditLogQueries
{
    /// <summary>CONTRACT_MAPPING #45, FR-CFG-03, BR-36, D-16: chỉ phân trang, mới nhất trước, không bộ lọc.</summary>
    /// <exception cref="ApiException">400 kèm <c>FieldErrors</c> khi <c>Page</c>/<c>PageSize</c> sai (BR-45).</exception>
    Task<PagedResult<AuditLogDto>> GetAsync(PagedQuery query, CancellationToken ct = default);
}

/// <summary>
/// BE-108: đọc Audit Log cho Admin. Chỉ đọc (bảng <c>audit_logs</c> có trigger chặn UPDATE/DELETE, BR-36). Người thực hiện lấy mã và họ tên
/// từ <c>users</c>; hành động của hệ thống (job nền, bootstrap) hoặc tài khoản đã xóa có <c>UserCode</c>/<c>UserName</c> null.
/// Không trả IP và User-Agent (hợp đồng không có hai trường này). <c>Details</c> đã được <see cref="AuditLogWriter"/> chặn khóa nhạy cảm
/// khi ghi, nên trả nguyên văn JSON.
/// </summary>
public sealed class AuditLogQueries(LiberoDbContext db) : IAuditLogQueries
{
    public async Task<PagedResult<AuditLogDto>> GetAsync(PagedQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Paging.CollectErrors(query, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        var totalCount = await db.AuditLogs.CountAsync(ct);
        if (!Paging.TryGetOffset(query.Page, query.PageSize, totalCount, out var offset))
            return Paging.Empty<AuditLogDto>(query.Page, query.PageSize, totalCount);

        var rows = await (
                from a in db.AuditLogs.AsNoTracking()
                join u in db.Users.AsNoTracking() on a.UserId equals u.UserId into users
                from u in users.DefaultIfEmpty()
                orderby a.CreatedAt descending, a.AuditLogId descending
                select new
                {
                    a.AuditLogId,
                    UserCode = u == null ? null : u.UserCode,
                    UserName = u == null ? null : u.FullName,
                    a.Action,
                    a.EntityType,
                    a.EntityId,
                    a.Details,
                    a.CreatedAt
                })
            .Skip(offset)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var items = rows.Select(r => new AuditLogDto
        {
            AuditId = r.AuditLogId,
            UserCode = r.UserCode,
            UserName = r.UserName,
            Action = r.Action,
            TargetType = r.EntityType,
            TargetId = r.EntityId,
            Detail = string.IsNullOrWhiteSpace(r.Details) || r.Details.Trim() == "{}" ? null : r.Details,
            CreatedAt = r.CreatedAt.ToUniversalTime()
        }).ToList();

        return Paging.Of<AuditLogDto>(items, query.Page, query.PageSize, totalCount);
    }
}
