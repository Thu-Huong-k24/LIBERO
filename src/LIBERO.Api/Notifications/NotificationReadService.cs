using LIBERO.Api.Data;
using LIBERO.Api.Middleware;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Notifications;
using Microsoft.EntityFrameworkCore;

namespace LIBERO.Api.Notifications;

/// <summary>
/// Đọc danh sách thông báo của người dùng và đánh dấu đã đọc (BE-111, CONTRACT_MAPPING #46–#48, UC-17, FR-NTF-01/02, D-17).
/// </summary>
public interface INotificationReadService
{
    Task<NotificationListDto> GetMineAsync(int userId, NotificationQuery query, CancellationToken ct = default);
    Task MarkAsReadAsync(int userId, int notificationId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(int userId, CancellationToken ct = default);
}

public sealed class NotificationReadService(LiberoDbContext db, TimeProvider time) : INotificationReadService
{
    public async Task<NotificationListDto> GetMineAsync(int userId, NotificationQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        Paging.CollectErrors(query, errors);
        if (errors.Count > 0)
            throw ApiException.Validation(errors);

        var dbUserId = IdConversion.ToDb(userId);
        var baseQuery = db.Notifications.AsNoTracking().Where(n => n.UserId == dbUserId);

        // UnreadCount luôn là tổng số chưa đọc của người dùng, không phụ thuộc UnreadOnly hay trang hiện tại.
        var unreadCount = await baseQuery.CountAsync(n => !n.IsRead, ct);

        var filtered = query.UnreadOnly ? baseQuery.Where(n => !n.IsRead) : baseQuery;
        var totalCount = await filtered.CountAsync(ct);

        if (!Paging.TryGetOffset(query.Page, query.PageSize, totalCount, out var offset))
        {
            return new NotificationListDto
            {
                Notifications = Paging.Empty<NotificationDto>(query.Page, query.PageSize, totalCount),
                UnreadCount = unreadCount
            };
        }

        var rows = await filtered
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.NotificationId)
            .Skip(offset)
            .Take(query.PageSize)
            .Select(n => new
            {
                n.NotificationId,
                n.NotificationType,
                n.Title,
                n.Message,
                n.TargetScreen,
                n.TargetTab,
                n.TargetRefId,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync(ct);

        var items = rows.Select(n => new NotificationDto
        {
            NotificationId = IdConversion.ToContract(n.NotificationId),
            Type = n.NotificationType,
            Title = n.Title,
            Message = n.Message,
            TargetScreen = n.TargetScreen,
            TargetTab = n.TargetTab,
            TargetRefId = n.TargetRefId,
            IsRead = n.IsRead,
            CreatedAt = n.CreatedAt
        }).ToList();

        return new NotificationListDto
        {
            Notifications = Paging.Of(items, query.Page, query.PageSize, totalCount),
            UnreadCount = unreadCount
        };
    }

    public async Task MarkAsReadAsync(int userId, int notificationId, CancellationToken ct = default)
    {
        if (notificationId <= 0)
            throw ApiException.NotFound("Không tìm thấy thông báo.");

        var dbUserId = IdConversion.ToDb(userId);
        var dbId = IdConversion.ToDb(notificationId);

        // Lọc theo cả UserId để thông báo của người khác cũng trả 404 thay vì lộ tồn tại bản ghi.
        var entity = await db.Notifications
            .SingleOrDefaultAsync(n => n.NotificationId == dbId && n.UserId == dbUserId, ct)
            ?? throw ApiException.NotFound("Không tìm thấy thông báo.");

        if (entity.IsRead)
            return;

        entity.IsRead = true;
        entity.ReadAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(int userId, CancellationToken ct = default)
    {
        var dbUserId = IdConversion.ToDb(userId);
        var now = time.GetUtcNow();

        await db.Notifications
            .Where(n => n.UserId == dbUserId && !n.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, now), ct);
    }
}

