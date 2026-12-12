using LIBERO.Api.Security;
using LIBERO.Contracts.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LIBERO.Api.Notifications;

/// <summary>Thông báo trong ứng dụng của người đang đăng nhập (BE-111, CONTRACT_MAPPING #46–#48, UC-17, FR-NTF-01/02).</summary>
[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(INotificationReadService service, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Danh sách thông báo phân trang kèm tổng số chưa đọc (CONTRACT_MAPPING #46, D-17).</summary>
    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> GetMine([FromQuery] NotificationQuery query, CancellationToken ct)
        => Ok(await service.GetMineAsync(currentUser.UserId, query, ct));

    /// <summary>Đánh dấu một thông báo là đã đọc (CONTRACT_MAPPING #47, idempotent).</summary>
    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken ct)
    {
        await service.MarkAsReadAsync(currentUser.UserId, id, ct);
        return Ok();
    }

    /// <summary>Đánh dấu toàn bộ thông báo của người đang đăng nhập là đã đọc (CONTRACT_MAPPING #48).</summary>
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken ct)
    {
        await service.MarkAllAsReadAsync(currentUser.UserId, ct);
        return Ok();
    }
}

