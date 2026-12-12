using System.Globalization;
using LIBERO.Contracts.Notifications;
using LIBERO.Models;
using LIBERO.Services.Notifications;
using LIBERO.Services.Time;

namespace LIBERO.Services.Api;

/// <summary>
/// Adapter <see cref="INotificationService"/> gọi <c>LIBERO.Api</c> (BE-111, CONTRACT_MAPPING #46–#48, D-17):
/// tải danh sách thông báo (<c>GET /api/notifications</c>), đánh dấu đã đọc một thông báo
/// (<c>PUT /api/notifications/{id}/read</c>) và đánh dấu tất cả đã đọc (<c>PUT /api/notifications/read-all</c>).
/// </summary>
public sealed class ApiNotificationService(ApiClient api, IClock? clock = null) : INotificationService
{
    public const int PageSize = 100;
    public const string InvalidResponseMessage = "Máy chủ trả về dữ liệu thông báo không hợp lệ. Vui lòng thử lại.";

    private readonly IClock _clock = clock ?? SystemClock.Instance;

    public async Task<ServiceResult<NotificationFeed>> GetNotificationsAsync(
        UserRole role, bool unreadOnly = false, CancellationToken cancellationToken = default)
    {
        var path = unreadOnly
            ? $"api/notifications?unreadOnly=true&page=1&pageSize={PageSize}"
            : $"api/notifications?page=1&pageSize={PageSize}";

        var result = await api.GetAsync<NotificationListDto>(path, cancellationToken);
        if (!result.IsSuccess)
            return result.Failure!.ToServiceResult<NotificationFeed>();

        var dto = result.Value;
        if (dto?.Notifications?.Items is null)
            return ServiceResult<NotificationFeed>.Fail(InvalidResponseMessage);

        var today = _clock.Now.Date;
        var items = dto.Notifications.Items.Select(n => Map(n, today)).ToList();
        return ServiceResult<NotificationFeed>.Ok(new NotificationFeed(items, dto.Notifications.TotalCount, dto.UnreadCount));
    }

    public async Task<ServiceResult> MarkAsReadAsync(string notificationId, CancellationToken cancellationToken = default)
    {
        if (!ApiIds.TryToApi(notificationId, out var id))
            return ServiceResult.Fail("Mã thông báo không hợp lệ.");

        var result = await api.PutAsync($"api/notifications/{id.ToString(CultureInfo.InvariantCulture)}/read", null, cancellationToken);
        return result.IsSuccess ? ServiceResult.Ok() : result.Failure!.ToServiceResult();
    }

    public async Task<ServiceResult> MarkAllAsReadAsync(CancellationToken cancellationToken = default)
    {
        var result = await api.PutAsync("api/notifications/read-all", null, cancellationToken);
        return result.IsSuccess ? ServiceResult.Ok() : result.Failure!.ToServiceResult();
    }

    private static AppNotification Map(NotificationDto dto, DateTime today)
    {
        var local = dto.CreatedAt.LocalDateTime;
        var (route, param) = MapTarget(dto.TargetScreen, dto.TargetTab, dto.TargetRefId);
        return new AppNotification(
            kind: MapKind(dto.Type),
            title: dto.Title,
            message: dto.Message,
            relativeTime: FormatRelativeDay(local.Date, today),
            time: local.ToString("HH:mm", CultureInfo.InvariantCulture),
            date: local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            isRead: dto.IsRead,
            targetRoute: route,
            targetParameter: param,
            id: ApiIds.ToUi(dto.NotificationId));
    }

    private static NotificationKind MapKind(NotificationType type) => type switch
    {
        NotificationType.Error => NotificationKind.Danger,
        NotificationType.Warning => NotificationKind.Warning,
        NotificationType.Success => NotificationKind.Success,
        _ => NotificationKind.Info
    };

    private static string FormatRelativeDay(DateTime date, DateTime today)
    {
        var days = (today.Date - date.Date).Days;
        return days switch
        {
            <= 0 => "Hôm nay",
            1 => "Hôm qua",
            <= 7 => $"{days} ngày trước",
            _ => date.ToString("dd/MM", CultureInfo.InvariantCulture)
        };
    }

    private static (AppRoute? Route, object? Parameter) MapTarget(string? screen, string? tab, string? refId) => screen switch
    {
        NotificationTargets.Dashboard => (AppRoute.Dashboard, null),
        NotificationTargets.BookDetail => string.IsNullOrWhiteSpace(refId)
            ? (AppRoute.Browse, null)
            : (AppRoute.BookDetail, refId),
        NotificationTargets.Reservations => (AppRoute.Reservations, null),
        NotificationTargets.Loans => (AppRoute.MyLoans, tab switch
        {
            NotificationTargets.LoansHistory => 1,
            NotificationTargets.LoansFines => 2,
            _ => 0
        }),
        NotificationTargets.Desk => (AppRoute.Desk, tab switch
        {
            NotificationTargets.DeskReturn => 1,
            NotificationTargets.DeskReservations => 2,
            _ => 0
        }),
        NotificationTargets.Books => (AppRoute.BookManagement, null),
        NotificationTargets.Users => (AppRoute.Users, null),
        NotificationTargets.Reports => (AppRoute.Reports, null),
        NotificationTargets.Config => (AppRoute.SystemConfig, tab switch
        {
            NotificationTargets.ConfigSmtp => 1,
            NotificationTargets.ConfigAudit => 2,
            _ => 0
        }),
        _ => (null, null)
    };
}

