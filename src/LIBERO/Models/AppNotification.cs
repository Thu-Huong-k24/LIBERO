namespace LIBERO.Models;

public enum NotificationKind
{
    Danger,
    Warning,
    Success,
    Info
}

/// <summary>Một thông báo trong ngăn thông báo. Dữ liệu demo lấy từ prototype.</summary>
public sealed class AppNotification
{
    public AppNotification(
        NotificationKind kind,
        string title,
        string message,
        string relativeTime,
        string time,
        string date,
        bool isRead,
        AppRoute? targetRoute,
        object? targetParameter = null,
        string? id = null)
    {
        Id = id;
        Kind = kind;
        Title = title;
        Message = message;
        RelativeTime = relativeTime;
        Time = time;
        Date = date;
        IsRead = isRead;
        TargetRoute = targetRoute;
        TargetParameter = targetParameter;
    }

    public string? Id { get; }
    public NotificationKind Kind { get; }
    public string Title { get; }
    public string Message { get; }
    public string RelativeTime { get; }
    public string Time { get; }
    public string Date { get; }
    public bool IsRead { get; set; }
    public AppRoute? TargetRoute { get; }
    public object? TargetParameter { get; }
}
