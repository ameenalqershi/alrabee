using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Identity.Sessions;

namespace AlRabee.Api.Endpoints;

internal static class SessionManagementEndpoints
{
    public static IEndpointRouteBuilder MapSessionManagementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/sessions").WithTags("Sessions")
            .RequireAuthorization(PublicSessionAuthentication.Policy);
        group.MapGet("/", ListAsync).WithName("ListPublicSessions").Produces<SessionResponse[]>().ProducesProblem(401);
        group.MapDelete("/{sessionId:guid}", RevokeAsync).WithName("RevokePublicSession").Produces(204).ProducesProblem(404).ProducesProblem(401);
        group.MapPost("/logout-all", RevokeAllAsync).WithName("LogoutAllPublicSessions").Produces(204).ProducesProblem(401);
        return endpoints;
    }

    private static Guid UserId(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    private static async Task<IResult> ListAsync(HttpContext context, ISessionManagement sessions, TimeProvider clock, CancellationToken ct) =>
        Results.Ok((await sessions.ListAsync(UserId(context), clock.GetUtcNow(), ct)).Select(SessionResponse.From).ToArray());

    private static async Task<IResult> RevokeAsync(Guid sessionId, HttpContext context, ISessionManagement sessions, TimeProvider clock, CancellationToken ct) =>
        await sessions.RevokeAsync(UserId(context), sessionId, clock.GetUtcNow(), ct)
            ? Results.NoContent() : Results.Problem(statusCode: 404);

    private static async Task<IResult> RevokeAllAsync(HttpContext context, ISessionManagement sessions, TimeProvider clock, CancellationToken ct)
    {
        await sessions.RevokeAllAsync(UserId(context), clock.GetUtcNow(), ct);
        return Results.NoContent();
    }
}
