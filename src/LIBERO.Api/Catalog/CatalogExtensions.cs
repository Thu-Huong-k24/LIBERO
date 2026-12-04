namespace LIBERO.Api.Catalog;

public static class CatalogExtensions
{
    public static IServiceCollection AddLiberoCatalog(this IServiceCollection services)
    {
        services.AddScoped<ICatalogService, CatalogService>();
        return services;
    }
}
