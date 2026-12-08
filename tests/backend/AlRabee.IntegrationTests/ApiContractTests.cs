using System.Net;
using System.Text.Json;
using AlRabee.Application.SystemInfo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class ApiContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Published_service_contract_matches_live_operation_and_fixture()
    {
        using var client = factory.CreateClient();
        using var live = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        using var published = Read("openapi/v1.json");
        using var fixture = Read("fixtures/v1/service.json");
        using var actual = JsonDocument.Parse(await client.GetStringAsync("/api/v1/service"));
        var liveOperation = live.RootElement.GetProperty("paths").GetProperty("/api/v1/service").GetProperty("get");
        var publishedOperation = published.RootElement.GetProperty("paths").GetProperty("/api/v1/service").GetProperty("get");
        Assert.Equal(publishedOperation.GetProperty("operationId").GetString(), liveOperation.GetProperty("operationId").GetString());
        Assert.True(liveOperation.GetProperty("responses").TryGetProperty("200", out _));
        Assert.True(liveOperation.GetProperty("responses").TryGetProperty("500", out _));
        Assert.Equal(fixture.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n),
            actual.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        foreach (var field in published.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("ServiceResponse").GetProperty("required").EnumerateArray())
            Assert.True(actual.RootElement.TryGetProperty(field.GetString()!, out _));
        Assert.Equal(TimeSpan.Zero, actual.RootElement.GetProperty("utcTime").GetDateTimeOffset().Offset);
        Assert.Equal(108, published.RootElement.GetProperty("paths").EnumerateObject().Count());
    }

    [Fact]
    public async Task Not_found_has_stable_code_and_nonempty_trace()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/missing");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using var fixture = Read("fixtures/v1/not-found.json");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(fixture.RootElement.GetProperty("code").GetString(), json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Unexpected_error_has_safe_stable_code()
    {
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISystemInfoQuery>();
            services.AddScoped<ISystemInfoQuery, FailingQuery>();
        }));
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/v1/service");
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("server.unexpected", json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("synthetic-private-message", body);
    }

    private static JsonDocument Read(string relative)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var file = Path.Combine(directory.FullName, "contracts", relative);
            if (File.Exists(file))
                return JsonDocument.Parse(File.ReadAllText(file));
            directory = directory.Parent;
        }
        throw new FileNotFoundException(relative);
    }

    public sealed class FailingQuery : ISystemInfoQuery
    {
        public ServiceInfo Execute() => throw new InvalidOperationException("synthetic-private-message");
    }
}
