using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace AlRabee.IntegrationTests;

public sealed class FinalSecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly HashSet<string> PublicOperations = new(StringComparer.Ordinal)
    {
        "GetServiceInfo","RegisterAccount","ConfirmEmail","ResendVerification","LoginPublicAccount","RefreshPublicSession",
        "RequestPasswordRecovery","CompletePasswordRecovery","GetWebSessionCsrf","LoginWebSession","RefreshWebSession","LogoutWebSession",
        "LoginStaff","GetStaffWebCsrf","LoginStaffWeb","LogoutStaffWeb","SearchPublicJobs","ReadPublicJob",
        "ListPublicOrganizations","ReadPublicOrganization"
    };

    [Fact]
    public async Task Every_versioned_operation_is_in_contract_and_every_private_operation_rejects_anonymous()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        using var live = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var path = new DirectoryInfo(AppContext.BaseDirectory);
        while (path != null && !File.Exists(Path.Combine(path.FullName, "contracts/openapi/v1.json"))) path = path.Parent;
        Assert.NotNull(path);
        using var published = JsonDocument.Parse(File.ReadAllText(Path.Combine(path.FullName, "contracts/openapi/v1.json")));
        static string[] Operations(JsonDocument doc) => doc.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(p => p.Value.EnumerateObject().Where(m => m.Name is "get" or "post" or "put" or "delete" or "patch").Select(m => m.Name + " " + p.Name.TrimEnd('/') + " " + m.Value.GetProperty("operationId").GetString())).Order(StringComparer.Ordinal).ToArray();
        Assert.True(Operations(published).SequenceEqual(Operations(live)), string.Join("\n", Operations(published).Except(Operations(live)).Select(x => "Published only: " + x).Concat(Operations(live).Except(Operations(published)).Select(x => "Live only: " + x))));
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(e => e.RoutePattern.RawText?.StartsWith("/api/v1/") == true).ToArray();
        Assert.Equal(202, routes.Sum(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Count));
        var publicNames = new HashSet<string>(StringComparer.Ordinal);
        int challenged = 0;
        foreach (var route in routes)
        {
            var name = route.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName;
            var protectedRoute = route.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 && route.Metadata.GetMetadata<IAllowAnonymous>() == null;
            if (!protectedRoute) { publicNames.Add(name); continue; }
            Assert.DoesNotContain(name, PublicOperations);
            var url = System.Text.RegularExpressions.Regex.Replace(route.RoutePattern.RawText!, @"\{[^}]+\}", "11111111-1111-4111-8111-111111111111");
            foreach (var verb in route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                using var req = new HttpRequestMessage(new HttpMethod(verb), url);
                if ((name.StartsWith("Upload") || name.StartsWith("Replace")) && name.EndsWith("CandidateCv"))
                {
                    req.Content = new ByteArrayContent("%PDF-1.7 synthetic"u8.ToArray());
                    req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
                }
                else if (verb is "POST" or "PUT" or "PATCH") req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                using var result = await client.SendAsync(req);
                Assert.True(result.StatusCode == HttpStatusCode.Unauthorized, $"{name} returned {(int)result.StatusCode}");
                Assert.True(result.Headers.CacheControl?.NoStore == true, name);
                challenged++;
            }
        }
        Assert.Equal(PublicOperations.Order(StringComparer.Ordinal), publicNames.Order(StringComparer.Ordinal));
        Assert.Equal(182, challenged);
    }

    [Fact]
    public async Task Production_blocks_cleartext_api_before_credentials_and_adds_security_headers()
    {
        using var host = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var plain = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost"), AllowAutoRedirect = false });
        using var result = await plain.PostAsync("/api/v1/sessions/login", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Forbidden, result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.OK, (await plain.GetAsync("/health/live")).StatusCode);
        using var secure = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await secure.GetAsync("/api/v1/service");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("max-age=31536000", response.Headers.GetValues("Strict-Transport-Security").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public void Production_database_rejects_unverified_tls_or_optional_schema()
    {
        using var host = factory.WithWebHostBuilder(b => b.UseEnvironment("Production").ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RuntimeDependencies:Enabled"] = "true",
            ["RuntimeDependencies:PostgresHost"] = "localhost",
            ["RuntimeDependencies:PostgresDatabase"] = "test",
            ["RuntimeDependencies:PostgresUsername"] = "test",
            ["RuntimeDependencies:PostgresPassword"] = "synthetic",
            ["RuntimeDependencies:StorageRoot"] = Path.GetTempPath(),
            ["RuntimeDependencies:VerifyPostgresTls"] = "false",
            ["RuntimeDependencies:RequireCurrentSchema"] = "false"
        })));
        var error = Record.Exception(() => { using var client = host.CreateClient(); });
        Assert.NotNull(error); Assert.Contains("Production database requires verified TLS", error.ToString());
    }
}
