using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Admin;

public static class AdminExtensions
{
    /// <summary>Đăng ký dịch vụ cấu hình hệ thống của Admin (BE-106, BE-107). Cần <c>AddLiberoNotifications</c> cho SMTP.</summary>
    public static IServiceCollection AddLiberoAdmin(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IBusinessParametersProvider, DbBusinessParametersProvider>();
        services.TryAddSingleton<ISecretProtector, AesGcmSecretProtector>();
        services.TryAddScoped<SystemConfigStore>();
        services.TryAddScoped<ISmtpSettingsProvider, DbSmtpSettingsProvider>();
        services.TryAddSingleton<ISmtpMailer, MailKitSmtpMailer>();
        services.TryAddScoped<ISystemConfigService, SystemConfigService>();
        services.TryAddScoped<ISmtpTestService, SmtpTestService>();
        return services;
    }
}
