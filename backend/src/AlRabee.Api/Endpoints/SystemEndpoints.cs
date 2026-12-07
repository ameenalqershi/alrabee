using AlRabee.Application.SystemInfo;
using AlRabee.Api.Contracts.V1;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace AlRabee.Api.Endpoints;

internal static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/service", (ISystemInfoQuery query) => TypedResults.Ok(ServiceResponse.From(query.Execute())))
            .WithName("GetServiceInfo")
            .WithTags("System")
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        // Liveness is process-only. Readiness includes registered dependency probes.
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
        return endpoints;
    }
}

