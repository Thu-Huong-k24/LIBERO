using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Notifications;

public static class NotificationsExtensions
{
    /// <summary>
    /// Đăng ký <see cref="INotificationService"/> và <see cref="IEmailSender"/>. Email mặc định là bản chỉ ghi log (chưa có worker gửi, BE-009);
    /// <see cref="ISmtpMailer"/> gửi thật qua MailKit theo mục cấu hình <c>Smtp</c>. Dùng <c>TryAdd</c> nên nơi khác đăng ký <see cref="OutboxEmailSender"/> trước đó sẽ được giữ nguyên.
    /// </summary>
    public static IServiceCollection AddLiberoNotifications(this IServiceCollection services)
    {
        services.TryAddScoped<INotificationService, NotificationService>();
        services.TryAddScoped<IEmailSender, LoggingEmailSender>();

        // BE-009 phần 1: đường truyền SMTP (MailKit). Cấu hình mục "Smtp"; chưa có nơi nghiệp vụ nào gọi trực tiếp (worker outbox là phần 2).
        services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.SectionName);
        services.TryAddSingleton<ISmtpMailer, MailKitSmtpMailer>();
        return services;
    }
}
