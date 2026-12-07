using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace AlRabee.IntegrationTests;

public sealed class RuntimeReadinessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public void Enabled_dependencies_without_credentials_fail_at_startup()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RuntimeDependencies:Enabled"] = "true",
                ["RuntimeDependencies:PostgresPassword"] = ""
            })));
        var error = Record.Exception(() => { using var client = host.CreateClient(); });
        Assert.NotNull(error);
        Assert.Contains("OptionsValidationException", error.ToString());
    }

    [Fact]
    public async Task Unreachable_database_and_storage_fail_readiness_but_not_liveness()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RuntimeDependencies:Enabled"] = "true",
                ["RuntimeDependencies:PostgresHost"] = "127.0.0.1",
                ["RuntimeDependencies:PostgresPort"] = "1",
                ["RuntimeDependencies:PostgresDatabase"] = "test",
                ["RuntimeDependencies:PostgresUsername"] = "test",
                ["RuntimeDependencies:PostgresPassword"] = "synthetic-secret",
                ["RuntimeDependencies:StorageRoot"] = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))
            })));
        using var client = host.CreateClient();
        using var ready = await client.GetAsync("/health/ready");
        using var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        var response = await ready.Content.ReadAsStringAsync();
        Assert.DoesNotContain("synthetic-secret", response);
        Assert.Equal("Unhealthy", response);
    }
}
