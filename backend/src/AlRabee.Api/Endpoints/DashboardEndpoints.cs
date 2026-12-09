using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Metrics;
using AlRabee.Domain.Authorization;

namespace AlRabee.Api.Endpoints;

internal static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboards(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            endpoints.MapGet(web ? "/api/v1/web/employer/dashboard" : "/api/v1/employer/dashboard", Employer)
                .WithName("Read" + suffix + "EmployerDashboard").WithTags("EmployerDashboard")
                .RequireAuthorization(web ? "EmployerWeb" : "EmployerBearer")
                .Produces<EmployerDashboard>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            endpoints.MapGet(web ? "/api/v1/staff/web/dashboard" : "/api/v1/staff/dashboard", Staff)
                .WithName("Read" + suffix + "StaffDashboard").WithTags("StaffDashboard")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReviewStaffing, web),
                    StaffAuthenticationHandler.PermissionPolicy(StaffPermission.PublishJob, web),
                    StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageApplications, web),
                    StaffAuthenticationHandler.PermissionPolicy(StaffPermission.CoordinateInterviews, web))
                .Produces<StaffDashboard>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        }
        return endpoints;
    }
    private static (Guid User, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }
    private static async Task<IResult> Employer(Guid? organization, HttpContext c, IRecruitmentDashboard service, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (organization == Guid.Empty) return Results.Problem(statusCode: 400);
        var result = await service.EmployerAsync(user, session, organization, ct);
        return result is null ? Results.Problem(statusCode: 403) : Results.Ok(result);
    }
    private static async Task<IResult> Staff(Guid? organization, HttpContext c, IRecruitmentDashboard service, CancellationToken ct)
    {
        var (user, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (organization == Guid.Empty) return Results.Problem(statusCode: 400);
        var result = await service.StaffAsync(user, session, organization, ct);
        return result is null ? Results.Problem(statusCode: 403) : Results.Ok(result);
    }
}
