using AlRabee.Infrastructure.Readiness;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AlRabee.UnitTests.Infrastructure;

public sealed class RuntimePostgresDataSourceTests
{
    [Fact]
    public async Task Disabled_database_allocates_no_pool_and_probe_is_healthy()
    {
        using var runtime = new RuntimePostgresDataSource(Options.Create(new RuntimeDependencyOptions()));
        Assert.Null(runtime.DataSource);
        var check = new PostgresReadinessCheck(runtime);
        Assert.Equal(HealthStatus.Healthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);
    }

    [Fact]
    public void Enabled_database_creates_pool_without_connecting_at_construction()
    {
        using var runtime = new RuntimePostgresDataSource(Options.Create(new RuntimeDependencyOptions
        {
            Enabled = true,
            PostgresHost = "127.0.0.1",
            PostgresPort = 1,
            PostgresUsername = "synthetic",
            PostgresDatabase = "test",
            PostgresPassword = "synthetic;password",
            StorageRoot = Path.GetTempPath()
        }));
        Assert.NotNull(runtime.DataSource);
    }
}
