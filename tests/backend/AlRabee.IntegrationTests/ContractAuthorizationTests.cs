using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.IntegrationTests;

public sealed class ContractAuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Published_security_schemes_match_actual_endpoint_policies()
    {
        using var client = factory.CreateClient();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "contracts/openapi/v1.json"))) root = root.Parent;
        Assert.NotNull(root);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName, "contracts/openapi/v1.json")));
        var operations = doc.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(p => p.Value.EnumerateObject().Where(m => m.Name is "get" or "post" or "put" or "delete" or "patch")
                .Select(m => (Path: p.Name, Method: m.Name, Operation: m.Value)))
            .ToDictionary(x => x.Operation.GetProperty("operationId").GetString()!, StringComparer.Ordinal);
        var schemes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PublicSession"] = "publicBearer",
            ["PublicWebSession"] = "webCookie",
            ["StaffMfa"] = "staffBearer",
            ["StaffWebMfa"] = "staffCookie"
        };
        var policies = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/v1/") == true).ToArray();
        var errors = new List<string>();
        foreach (var route in routes)
        {
            var name = route.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName;
            var item = operations[name];
            var expected = item.Operation.TryGetProperty("security", out var security)
                ? security.EnumerateArray().SelectMany(x => x.EnumerateObject().Select(s => s.Name)).Distinct().Order(StringComparer.Ordinal).ToArray()
                : Array.Empty<string>();
            var policy = route.Metadata.GetMetadata<IAllowAnonymous>() != null ? null :
                await AuthorizationPolicy.CombineAsync(policies, route.Metadata.GetOrderedMetadata<IAuthorizeData>());
            var actual = policy?.AuthenticationSchemes.Select(s => schemes[s]).Distinct().Order(StringComparer.Ordinal).ToArray() ?? [];
            if (!expected.SequenceEqual(actual)) errors.Add($"{name}: contract [{string.Join(",", expected)}], endpoint [{string.Join(",", actual)}]");
            if (item.Path.Contains("/web/") && item.Method is "post" or "put" or "patch" or "delete")
            {
                if (!item.Operation.TryGetProperty("parameters", out var parameters) || !parameters.EnumerateArray().Any(p =>
                    p.GetProperty("in").GetString() == "header" && p.GetProperty("name").GetString() == "X-CSRF-TOKEN" && p.GetProperty("required").GetBoolean()))
                    errors.Add($"{name}: required web CSRF header missing");
            }
        }
        Assert.Equal(194, operations.Count);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }
}
