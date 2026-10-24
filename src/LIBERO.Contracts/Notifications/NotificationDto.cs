namespace LIBERO.Contracts.Notifications;

/// <summary>Một thông báo trong ứng dụng (UC-17, SDD §3.3.11).</summary>
public sealed class NotificationDto
{
    public required int NotificationId { get; init; }

    public required NotificationType Type { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }

    /// <summary>Màn hình điều hướng khi mở, giá trị trong <see cref="NotificationTargets"/> (null = chỉ đánh dấu đã đọc).</summary>
    public string? TargetScreen { get; init; }

    /// <summary>Tab của màn hình đích, giá trị trong <see cref="NotificationTargets"/> (prototype: <c>go[2]</c>).</summary>
    public string? TargetTab { get; init; }

    /// <summary>Mã đối tượng liên quan, ví dụ "RS-1031", "TX-2401".</summary>
    public string? TargetRefId { get; init; }

    public required bool IsRead { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
