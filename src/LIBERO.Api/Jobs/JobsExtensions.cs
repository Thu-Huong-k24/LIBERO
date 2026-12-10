using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LIBERO.Api.Jobs;

public sealed class CirculationJobsOptions
{
    public const string SectionName = "Jobs";
    public bool Enabled { get; set; } = true;
}

public static class JobsExtensions
{
    public static IServiceCollection AddLiberoJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CirculationJobsOptions>().Bind(configuration.GetSection(CirculationJobsOptions.SectionName));
        services.AddScoped<CirculationJobRunner>();
        services.AddHostedService<CirculationJobsHostedService>();
        return services;
    }
}

