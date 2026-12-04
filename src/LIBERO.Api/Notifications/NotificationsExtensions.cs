using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Notifications;

public static class NotificationsExtensions
{
    /// <summary>
    /// Đăng ký <see cref="INotificationService"/> và <see cref="IEmailSender"/>. Email mặc định là bản chỉ ghi log (chưa có worker gửi, BE-009);
    /// dùng <c>TryAdd</c> nên nơi khác đăng ký <see cref="OutboxEmailSender"/> trước đó sẽ được giữ nguyên.
    /// </summary>
    public static IServiceCollection AddLiberoNotifications(this IServiceCollection services)
    {
        services.TryAddScoped<INotificationService, NotificationService>();
        services.TryAddScoped<IEmailSender, LoggingEmailSender>();
        return services;
    }
}
