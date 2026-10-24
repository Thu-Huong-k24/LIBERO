using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Notifications;

/// <summary>
/// Phản hồi của GET /api/notifications: một trang thông báo kèm tổng số chưa đọc cho chuông (UC-17 bước 1–2).
/// SDD §4 không có endpoint đếm riêng, nên số chưa đọc đi kèm danh sách — ĐỀ XUẤT.
/// </summary>
public sealed class NotificationListDto
{
    public required PagedResult<NotificationDto> Notifications { get; init; }

    /// <summary>Tổng chưa đọc của người dùng, không phụ thuộc bộ lọc/trang.</summary>
    public required int UnreadCount { get; init; }
}
