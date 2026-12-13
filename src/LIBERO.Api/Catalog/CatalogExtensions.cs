using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Catalog;

public static class CatalogExtensions
{
    public static IServiceCollection AddLiberoCatalog(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CoverStorageOptions>().Bind(configuration.GetSection(CoverStorageOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IBookCoverStorage, LocalBookCoverStorage>();
        services.AddScoped<ICatalogQueries, CatalogQueries>();
        services.AddScoped<IBookAdminService, BookAdminService>();
        services.AddScoped<IWishlistService, WishlistService>();
        services.AddScoped<IBookReviewService, BookReviewService>();
        return services;
    }
}
