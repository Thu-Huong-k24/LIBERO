using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LIBERO.Api.Loans;

public static class LoansExtensions
{
    public static IServiceCollection AddLiberoLoans(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IBusinessParametersProvider, DbBusinessParametersProvider>();
        services.AddScoped<ILoanRepository, EfLoanRepository>();
        services.AddScoped<LoanService>();
        services.AddScoped<LoanQueries>();
        services.AddScoped<LoanMaintenanceService>();
        return services;
    }
}

