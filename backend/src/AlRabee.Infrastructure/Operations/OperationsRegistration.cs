using AlRabee.Application.Operations;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Readiness;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
namespace AlRabee.Infrastructure.Operations;

public static class OperationsRegistration
{
    public static IServiceCollection AddOperations(this IServiceCollection services)
    {
        services.AddOptions<ExpirationOptions>().BindConfiguration("JobExpiration").Validate(o => o.Valid(), "Invalid expiration worker settings.").ValidateOnStart();
        services.AddScoped<ExpirationWorker>(); services.AddHostedService<ExpirationHostedWorker>();
        services.AddScoped<IOperationsQuery, EfOperationsQuery>();
        services.AddHealthChecks().AddCheck<SchemaReadiness>("schema", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
        return services;
    }
}
public sealed class SchemaReadiness(IServiceScopeFactory scopes, IOptions<RuntimeDependencyOptions> runtime, IOptions<ExpirationOptions> expiry) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Development compose smoke deliberately starts an empty DB. Production should require current schema.
        if (!runtime.Value.RequireCurrentSchema && !expiry.Value.Enabled) return HealthCheckResult.Healthy("Schema check disabled.");
        if (!runtime.Value.Enabled) return HealthCheckResult.Unhealthy("Persistence not configured.");
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AlRabeeDbContext>();
            return (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any()
                ? HealthCheckResult.Unhealthy("Schema migration required.") : HealthCheckResult.Healthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return HealthCheckResult.Unhealthy("Schema unavailable."); }
    }
}
