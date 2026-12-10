using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Reservations;

public static class ReservationsExtensions
{
    public static IServiceCollection AddLiberoReservations(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IBusinessParametersProvider, DbBusinessParametersProvider>();
        services.AddScoped<IReservationRepository, EfReservationRepository>();
        services.AddScoped<ReservationService>();
        services.AddScoped<ReservationQueries>();
        services.AddScoped<ReservationReminderService>();
        return services;
    }
}

