using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace AlRabee.Infrastructure.Readiness;

public sealed class PostgresReadinessCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is 1 ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Database probe returned an unexpected result.");
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException)
        {
            // Never attach the exception or connection string to the health response.
            return HealthCheckResult.Unhealthy("Database unavailable.");
        }
    }
}
