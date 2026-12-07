using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Readiness;

public static class RuntimeDependencyRegistration
{
    public static IServiceCollection AddRuntimeDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RuntimeDependencyOptions>()
            .Bind(configuration.GetSection(RuntimeDependencyOptions.SectionName))
            .Validate(options => options.IsValid(), "Enabled runtime dependencies require database settings and an absolute storage root.")
            .ValidateOnStart();

        // Always register probes. Resolve the final bound settings at runtime, not during builder registration.
        services.AddSingleton<RuntimePostgresDataSource>();
        services.AddHealthChecks()
            .AddCheck<PostgresReadinessCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(5))
            .AddCheck<PrivateStorageReadinessCheck>("private-storage", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
        return services;
    }
}
