using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Admin;

public static class AdminExtensions
{
    /// <summary>Đăng ký dịch vụ cấu hình hệ thống của Admin (BE-106).</summary>
    public static IServiceCollection AddLiberoAdmin(this IServiceCollection services)
    {
        services.TryAddScoped<IBusinessParametersProvider, DbBusinessParametersProvider>();
        services.TryAddScoped<ISystemConfigService, SystemConfigService>();
        return services;
    }
}
