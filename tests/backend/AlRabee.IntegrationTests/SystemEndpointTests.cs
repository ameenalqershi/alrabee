using System.Net;
using System.Text.Json;
using AlRabee.Application.SystemInfo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AlRabee.IntegrationTests;

public sealed class SystemEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_return_healthy(string path)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Readiness_fails_for_unhealthy_dependency_but_liveness_remains_healthy()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddHealthChecks().AddCheck("dependency", () => HealthCheckResult.Unhealthy("test"), tags: ["ready"])));
        using var client = host.CreateClient();
        using var readiness = await client.GetAsync("/health/ready");
        using var liveness = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readiness.StatusCode);
        Assert.Equal(HttpStatusCode.OK, liveness.StatusCode);
    }

    [Fact]
    public async Task Service_endpoint_returns_stable_json_contract()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/service");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("AlRabee API", doc.RootElement.GetProperty("name").GetString());
        Assert.Equal("1.0", doc.RootElement.GetProperty("version").GetString());
        Assert.Equal(TimeSpan.Zero, doc.RootElement.GetProperty("utcTime").GetDateTimeOffset().Offset);
    }

    [Fact]
    public async Task Openapi_exposes_versioned_service_endpoint()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("paths").TryGetProperty("/api/v1/service", out _));
    }

    [Fact]
    public async Task Openapi_is_not_public_in_production()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/unknown");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, doc.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Unhandled_exception_returns_safe_problem_details()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISystemInfoQuery>();
            services.AddScoped<ISystemInfoQuery, ThrowingQuery>();
        }));
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/v1/service");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("synthetic-secret-value", json);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(500, doc.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Service_endpoint_rejects_unsupported_method()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/v1/service", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    public sealed class ThrowingQuery : ISystemInfoQuery
    {
        public ServiceInfo Execute() => throw new InvalidOperationException("synthetic-secret-value");
    }
}
