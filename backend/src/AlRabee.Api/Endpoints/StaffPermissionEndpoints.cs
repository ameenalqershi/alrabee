using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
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
        var web = endpoints.MapGroup("/api/v1/staff/web/accounts").WithTags("StaffWebManagement")
            .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageStaff, true));
        web.MapPut("/{userId:guid}/permissions", ReplaceWeb).WithName("ReplaceStaffWebPermissions").Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        web.MapPost("/{userId:guid}/disable", DisableWeb).WithName("DisableStaffWebAccount").Produces(204).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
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

    private static async Task<IResult> ReplaceWeb(Guid userId, ReplacePermissionsRequest request, HttpContext context,
        IAntiforgery antiforgery, IStaffPermissionManagement management, CancellationToken ct)
    {
        if (!await StaffWebBoundary.ValidateMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        return await Replace(userId, request, context, management, ct);
    }

    private static async Task<IResult> DisableWeb(Guid userId, HttpContext context, IAntiforgery antiforgery,
        IStaffPermissionManagement management, CancellationToken ct)
    {
        if (!await StaffWebBoundary.ValidateMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        return await Disable(userId, context, management, ct);
    }

    private static (Guid, Guid) Identity(HttpContext context) =>
        (Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(context.User.FindFirstValue("session_id")!));
}
