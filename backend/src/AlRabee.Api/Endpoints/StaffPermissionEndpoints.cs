using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;

namespace AlRabee.Api.Endpoints;

internal static class StaffPermissionEndpoints
{
    public sealed record ReplacePermissionsRequest(string[]? Permissions);

    public static IEndpointRouteBuilder MapStaffPermissionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/staff/accounts").WithTags("StaffManagement")
            .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageStaff));
        group.MapPut("/{userId:guid}/permissions", Replace).WithName("ReplaceStaffPermissions").Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        group.MapPost("/{userId:guid}/disable", Disable).WithName("DisableStaffAccount").Produces(204).ProducesProblem(401).ProducesProblem(403);
        return endpoints;
    }

    private static async Task<IResult> Replace(Guid userId, ReplacePermissionsRequest request, HttpContext context, IStaffPermissionManagement management, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (request.Permissions is null || request.Permissions.Length > 14) return Results.Problem(statusCode: 400);
        var permissions = new List<StaffPermission>();
        foreach (var name in request.Permissions)
        {
            if (!Enum.TryParse<StaffPermission>(name, false, out var permission) || !Enum.IsDefined(permission) || permission.ToString() != name)
                return Results.Problem(statusCode: 400);
            permissions.Add(permission);
        }
        var (actor, session) = Identity(context);
        return await management.ReplaceAsync(actor, session, userId, permissions, ct)
            ? Results.NoContent() : Results.Problem(statusCode: 403);
    }

    private static async Task<IResult> Disable(Guid userId, HttpContext context, IStaffPermissionManagement management, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var (actor, session) = Identity(context);
        return await management.DisableAsync(actor, session, userId, ct) ? Results.NoContent() : Results.Problem(statusCode: 403);
    }

    private static (Guid, Guid) Identity(HttpContext context) =>
        (Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(context.User.FindFirstValue("session_id")!));
}
