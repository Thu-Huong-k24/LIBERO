using LIBERO.Api.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Notifications;

public static class NotificationsExtensions
{
    /// <summary>
    /// Đăng ký thông báo trong ứng dụng và email (BE-008, BE-009). <see cref="IEmailSender"/> mặc định là <see cref="OutboxEmailSender"/>:
    /// giao dịch nghiệp vụ chỉ xếp email vào <c>email_outbox</c>, <see cref="EmailOutboxWorker"/> gửi sau commit qua <see cref="ISmtpMailer"/>
    /// với cấu hình SMTP đọc từ <c>system_configs</c> (D-29). Dùng <c>TryAdd</c> nên nơi khác (ví dụ test) đăng ký trước sẽ được giữ nguyên.
    /// </summary>
    public static IServiceCollection AddLiberoNotifications(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<INotificationService, NotificationService>();
        services.TryAddScoped<INotificationReadService, NotificationReadService>();
        services.TryAddScoped<IEmailSender, OutboxEmailSender>();

        services.TryAddSingleton<ISecretProtector, AesGcmSecretProtector>();
        services.TryAddScoped<SystemConfigStore>();
        services.TryAddScoped<ISmtpSettingsProvider, DbSmtpSettingsProvider>();
        services.TryAddSingleton<ISmtpMailer, MailKitSmtpMailer>();

        services.AddOptions<EmailOutboxOptions>().BindConfiguration(EmailOutboxOptions.SectionName);
        services.TryAddScoped<EmailOutboxDispatcher>();
        services.AddHostedService<EmailOutboxWorker>();
        return services;
    }
}
