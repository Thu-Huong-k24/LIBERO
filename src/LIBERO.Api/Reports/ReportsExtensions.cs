using Microsoft.Extensions.DependencyInjection;

namespace LIBERO.Api.Reports;

public static class ReportsExtensions
{
    public static IServiceCollection AddLiberoReports(this IServiceCollection services)
    {
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportSummaryService, ReportSummaryService>();
        return services;
    }
}

