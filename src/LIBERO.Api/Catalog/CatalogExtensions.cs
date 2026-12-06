using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Catalog;

public static class CatalogExtensions
{
    public static IServiceCollection AddLiberoCatalog(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICatalogService, CatalogService>();
        return services;
    }
}
