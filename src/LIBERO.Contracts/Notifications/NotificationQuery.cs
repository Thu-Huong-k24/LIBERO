using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Notifications;

/// <summary>Lọc "Tất cả / Chưa đọc" (UC-17 [A2], SDD "GET /api/notifications"). Chỉ trả thông báo của người đang đăng nhập.</summary>
public sealed class NotificationQuery : PagedQuery
{
    public bool UnreadOnly { get; set; }
}
