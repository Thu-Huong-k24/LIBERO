using LIBERO.Models;

namespace LIBERO.Services.Notifications;

/// <summary>Dữ liệu thông báo mẫu lấy từ prototype (16 thông báo, 3 vai trò).</summary>
public sealed class MockNotificationService : INotificationService
{
    private readonly Dictionary<UserRole, List<AppNotification>> _data = new()
    {
        [UserRole.Reader] = new List<AppNotification>
        {
            new(NotificationKind.Danger, "Tiền phạt chưa thanh toán",
                "Bạn còn khoản phạt 15.000 ₫ cho phiếu TX-2401 (quá hạn 3 ngày). Vui lòng thanh toán tại quầy thủ thư.",
                "Hôm nay", "08:30", "18/10/2026", false, AppRoute.MyLoans, id: "M-R1"),
            new(NotificationKind.Danger, "Sách đã quá hạn trả",
                "“Computer Networking” đã quá hạn 6 ngày. Phạt tạm tính 30.000 ₫, vui lòng trả sách sớm.",
                "Hôm nay", "07:45", "18/10/2026", false, AppRoute.MyLoans, id: "M-R2"),
            new(NotificationKind.Warning, "Sắp đến hạn trả",
                "“Introduction to Algorithms” đến hạn vào 19/10/2026 (còn 1 ngày). Gia hạn nếu bạn cần thêm thời gian.",
                "Hôm nay", "07:30", "18/10/2026", false, AppRoute.MyLoans, id: "M-R3"),
            new(NotificationKind.Warning, "Đơn đặt giữ sắp hết hạn",
                "Đơn RS-1031 chỉ còn được giữ 12 giờ. Hãy đến quầy nhận sách.",
                "Hôm qua", "20:05", "17/10/2026", false, AppRoute.Reservations, id: "M-R4"),
            new(NotificationKind.Success, "Đơn đặt giữ đã được xác nhận",
                "Đơn RS-1042 (Database System Concepts) đã được thủ thư xác nhận, giữ trong 72 giờ.",
                "Hôm qua", "16:20", "17/10/2026", true, AppRoute.Reservations, id: "M-R5"),
            new(NotificationKind.Info, "Sách bạn quan tâm có bản mới",
                "“Clean Architecture” vừa có thêm bản sao tại Tầng 3 · B4.",
                "3 ngày trước", "09:00", "15/10/2026", true, AppRoute.BookDetail, "B002", id: "M-R6")
        },
        [UserRole.Librarian] = new List<AppNotification>
        {
            new(NotificationKind.Danger, "37 sách đang quá hạn",
                "Có 37 phiếu mượn quá hạn cần nhắc nhở hoặc xử lý phạt.",
                "Hôm nay", "08:00", "18/10/2026", false, AppRoute.Reports, id: "M-L1"),
            new(NotificationKind.Danger, "Báo mất sách cần đối soát",
                "1 bản “AI: A Modern Approach” báo mất. Phí đền bù: 610.000 ₫ + 20.000 ₫ phí xử lý.",
                "Hôm nay", "07:40", "18/10/2026", false, AppRoute.Desk, id: "M-L2"),
            new(NotificationKind.Warning, "6 đơn đặt giữ chờ xác nhận",
                "Đơn đặt giữ mới từ độc giả đang chờ bạn xác nhận.",
                "Hôm nay", "07:15", "18/10/2026", false, AppRoute.Desk, id: "M-L3"),
            new(NotificationKind.Warning, "Sách sắp hết kho",
                "“Clean Architecture” chỉ còn 1 bản sao khả dụng.",
                "Hôm qua", "17:30", "17/10/2026", true, AppRoute.BookManagement, id: "M-L4"),
            new(NotificationKind.Success, "Thu phạt thành công",
                "Đã thu 30.000 ₫ cho phiếu TX-2404.",
                "Hôm qua", "09:15", "17/10/2026", true, AppRoute.Desk, id: "M-L5")
        },
        [UserRole.Admin] = new List<AppNotification>
        {
            new(NotificationKind.Danger, "Gửi email SMTP thất bại",
                "3 lần gửi mã OTP lỗi trong 1 giờ qua. Vui lòng kiểm tra cấu hình SMTP.",
                "Hôm nay", "09:02", "18/10/2026", false, AppRoute.SystemConfig, id: "M-A1"),
            new(NotificationKind.Danger, "Tài khoản bị khóa do đăng nhập sai",
                "Tài khoản 21520345 bị khóa sau 5 lần đăng nhập sai liên tiếp.",
                "Hôm nay", "08:10", "18/10/2026", false, AppRoute.Users, id: "M-A2"),
            new(NotificationKind.Warning, "Yêu cầu đổi vai trò",
                "Nguyễn Thị Lan được đề xuất nâng quyền lên Admin, chờ phê duyệt.",
                "Hôm qua", "15:40", "17/10/2026", false, AppRoute.Users, id: "M-A3"),
            new(NotificationKind.Info, "Doanh thu phạt tăng 26%",
                "Doanh thu phạt tháng này đạt 2.650.000 ₫.",
                "Hôm qua", "08:00", "17/10/2026", true, AppRoute.Reports, id: "M-A4"),
            new(NotificationKind.Success, "Sao lưu dữ liệu hoàn tất",
                "Bản sao lưu tự động lúc 02:00 đã hoàn tất.",
                "17/10", "02:00", "17/10/2026", true, AppRoute.SystemConfig, id: "M-A5")
        }
    };

    public Task<ServiceResult<NotificationFeed>> GetNotificationsAsync(
        UserRole role, bool unreadOnly = false, CancellationToken cancellationToken = default)
    {
        var all = _data[role];
        var unreadCount = all.Count(n => !n.IsRead);
        var items = unreadOnly ? all.Where(n => !n.IsRead).ToList() : all.ToList();
        return Task.FromResult(ServiceResult<NotificationFeed>.Ok(new NotificationFeed(items, all.Count, unreadCount)));
    }

    public Task<ServiceResult> MarkAsReadAsync(string notificationId, CancellationToken cancellationToken = default)
    {
        var match = _data.Values.SelectMany(list => list).FirstOrDefault(n => n.Id == notificationId);
        if (match is not null)
            match.IsRead = true;
        return Task.FromResult(ServiceResult.Ok());
    }

    public Task<ServiceResult> MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        foreach (var item in _data.Values.SelectMany(list => list))
            item.IsRead = true;
        return Task.FromResult(ServiceResult.Ok());
    }
}
