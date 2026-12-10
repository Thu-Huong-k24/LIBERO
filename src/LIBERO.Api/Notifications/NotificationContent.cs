using LIBERO.Contracts.Notifications;

namespace LIBERO.Api.Notifications;

/// <summary>
/// Nội dung một thông báo trong ứng dụng (BR-25, bảng <c>notifications</c>).
/// <see cref="TargetScreen"/>/<see cref="TargetTab"/> phải là giá trị trong <see cref="NotificationTargets"/> (D-17);
/// <see cref="TargetRefId"/> là mã đối tượng liên quan ("RS-1031", "TX-2401", BookId với màn <c>detail</c>).
/// Không đặt target thì thông báo chỉ được đánh dấu đã đọc khi mở.
/// </summary>
public sealed record NotificationContent(
    NotificationType Type,
    string Title,
    string Message,
    string? TargetScreen = null,
    string? TargetTab = null,
    string? TargetRefId = null,
    bool IsImportant = false)
{
    internal const int MaxTitle = 150;
    internal const int MaxMessage = 500;
    internal const int MaxRefId = 50;

    // Tab hợp lệ theo từng màn hình. Màn không có trong bảng này không có tab.
    private static readonly Dictionary<string, string[]> TabsByScreen = new()
    {
        [NotificationTargets.Loans] = [NotificationTargets.LoansActive, NotificationTargets.LoansHistory, NotificationTargets.LoansFines],
        [NotificationTargets.Desk] = [NotificationTargets.DeskBorrow, NotificationTargets.DeskReturn, NotificationTargets.DeskReservations],
        [NotificationTargets.Config] = [NotificationTargets.ConfigBusiness, NotificationTargets.ConfigSmtp, NotificationTargets.ConfigAudit]
    };

    private static readonly HashSet<string> Screens =
    [
        NotificationTargets.Dashboard, NotificationTargets.BookDetail, NotificationTargets.Reservations, NotificationTargets.Loans,
        NotificationTargets.Desk, NotificationTargets.Books, NotificationTargets.Users, NotificationTargets.Reports, NotificationTargets.Config
    ];

    /// <exception cref="ArgumentException">Nội dung sai: đây là lỗi lập trình ở nơi gọi, không phải lỗi người dùng.</exception>
    /// <summary>Cắt <paramref name="message"/> cho vừa <see cref="MaxMessage"/> ký tự, thêm "..." khi bị cắt.</summary>
    public static string FitMessage(string message)
        => message.Length <= MaxMessage ? message : message[..(MaxMessage - 3)] + "...";

    internal void Validate()
    {
        if (!Enum.IsDefined(Type))
            throw new ArgumentException($"Loại thông báo không hợp lệ: {Type}.", nameof(Type));
        if (string.IsNullOrWhiteSpace(Title) || Title.Length > MaxTitle)
            throw new ArgumentException($"Title bắt buộc và tối đa {MaxTitle} ký tự.", nameof(Title));
        if (string.IsNullOrWhiteSpace(Message) || Message.Length > MaxMessage)
            throw new ArgumentException($"Message bắt buộc và tối đa {MaxMessage} ký tự.", nameof(Message));
        if (TargetRefId is { Length: > MaxRefId })
            throw new ArgumentException($"TargetRefId tối đa {MaxRefId} ký tự.", nameof(TargetRefId));

        if (TargetScreen is null)
        {
            if (TargetTab is not null || TargetRefId is not null)
                throw new ArgumentException("TargetTab/TargetRefId cần có TargetScreen.", nameof(TargetScreen));
            return;
        }

        if (!Screens.Contains(TargetScreen))
            throw new ArgumentException($"TargetScreen '{TargetScreen}' không có trong NotificationTargets.", nameof(TargetScreen));

        if (TargetTab is not null
            && !(TabsByScreen.TryGetValue(TargetScreen, out var tabs) && tabs.Contains(TargetTab)))
            throw new ArgumentException($"TargetTab '{TargetTab}' không thuộc màn hình '{TargetScreen}'.", nameof(TargetTab));
    }
}
