using LIBERO.Models;

namespace LIBERO.Services.Notifications;

public sealed record NotificationFeed(IReadOnlyList<AppNotification> Items, int TotalCount, int UnreadCount);

public interface INotificationService
{
    /// <summary>Danh sách thông báo (mới nhất trước) kèm tổng số bản ghi và số chưa đọc.</summary>
    Task<ServiceResult<NotificationFeed>> GetNotificationsAsync(UserRole role, bool unreadOnly = false, CancellationToken cancellationToken = default);

    Task<ServiceResult> MarkAsReadAsync(string notificationId, CancellationToken cancellationToken = default);

    Task<ServiceResult> MarkAllAsReadAsync(CancellationToken cancellationToken = default);
}
