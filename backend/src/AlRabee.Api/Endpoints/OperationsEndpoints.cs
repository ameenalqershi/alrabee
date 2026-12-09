using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Operations;
using AlRabee.Domain.Authorization;
namespace AlRabee.Api.Endpoints;

internal static class OperationsEndpoints
{
    public static IEndpointRouteBuilder MapOperations(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/staff/web/operations" : "/api/v1/staff/operations").WithTags("Operations")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReadAudit, web));
            group.MapGet("/audit", Audit).WithName("List" + suffix + "Audit").Produces<AuditPage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            group.MapGet("/status", Status).WithName("Read" + suffix + "OperationsStatus").Produces<OperationsStatus>().ProducesProblem(401).ProducesProblem(403);
            group.MapGet("/accounts/{id:guid}/history", Account).WithName("Read" + suffix + "AccountHistory")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageUsers, web))
                .Produces<AccountDecision[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        }
        return endpoints;
    }
    private static (Guid Actor, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }
    private static async Task<IResult> Audit(Guid? target, string? action, DateTimeOffset? before, Guid? beforeId, int? limit, HttpContext c, IOperationsQuery s, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var size = limit ?? 50; if (size is < 1 or > 100 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty || action?.Length > 128) return Results.Problem(statusCode: 400);
        var rows = await s.AuditAsync(actor, session, target, action, before?.ToUniversalTime(), beforeId, size, ct);
        return rows == null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }
    private static async Task<IResult> Status(HttpContext c, IOperationsQuery s, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var result = await s.StatusAsync(actor, session, ct); return result == null ? Results.Problem(statusCode: 403) : Results.Ok(result);
    }
    private static async Task<IResult> Account(Guid id, HttpContext c, IOperationsQuery s, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await s.AccountHistoryAsync(actor, session, id, ct); return rows == null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
}
