using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Auditing;

public static class AuditingExtensions
{
    public static IServiceCollection AddLiberoAuditing(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<IAuditLogWriter, AuditLogWriter>();
        services.TryAddScoped<IAuditLogQueries, AuditLogQueries>();
        return services;
    }
}
