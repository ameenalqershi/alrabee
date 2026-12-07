using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AlRabee.Infrastructure.Readiness;

public static class RuntimeDependencyRegistration
{
    public static IServiceCollection AddRuntimeDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(RuntimeDependencyOptions.SectionName);
        services.AddOptions<RuntimeDependencyOptions>()
            .Bind(section)
            .Validate(options => options.IsValid(), "Enabled runtime dependencies require database settings and an absolute storage root.")
            .ValidateOnStart();

        if (!section.GetValue<bool>(nameof(RuntimeDependencyOptions.Enabled)))
            return services;

        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<RuntimeDependencyOptions>>().Value;
            var connection = new NpgsqlConnectionStringBuilder
            {
                Host = options.PostgresHost,
                Port = options.PostgresPort,
                Database = options.PostgresDatabase,
                Username = options.PostgresUsername,
                Password = options.PostgresPassword,
                Timeout = 3,
                CommandTimeout = 3,
                IncludeErrorDetail = false,
                PersistSecurityInfo = false
            };
            return NpgsqlDataSource.Create(connection.ConnectionString);
        });
        services.AddHealthChecks()
            .AddCheck<PostgresReadinessCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(5))
            .AddCheck<PrivateStorageReadinessCheck>("private-storage", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
        return services;
    }
}
