using LIBERO.Models;

namespace LIBERO.Services.Notifications;

public interface INotificationService
{
    /// <summary>Danh sách thông báo của vai trò (mới nhất trước). Trạng thái đã đọc nằm trong từng đối tượng.</summary>
    IReadOnlyList<AppNotification> GetNotifications(UserRole role);
}
