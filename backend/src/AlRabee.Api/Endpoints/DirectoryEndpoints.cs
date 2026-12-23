using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Directories;
using AlRabee.Domain.Authorization;

namespace AlRabee.Api.Endpoints;

internal static class DirectoryEndpoints
{
    public static IEndpointRouteBuilder MapDirectories(this IEndpointRouteBuilder endpoints)
    {
        var pub = endpoints.MapGroup("/api/v1/organizations").WithTags("PublicOrganizations").AllowAnonymous();
        pub.MapGet("", ListPublic).WithName("ListPublicOrganizations").Produces<PublicOrganizationPage>().ProducesProblem(400);
        pub.MapGet("/{id:guid}", ReadPublic).WithName("ReadPublicOrganization").Produces<PublicOrganizationProfile>().ProducesProblem(404);
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var accounts = endpoints.MapGroup(web ? "/api/v1/staff/web/accounts" : "/api/v1/staff/accounts").WithTags("StaffAccounts")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageUsers, web));
            accounts.MapGet("", ListAccounts).WithName("List" + suffix + "StaffDirectoryAccounts")
                .Produces<StaffAccountPage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            accounts.MapGet("/{id:guid}", ReadAccount).WithName("Read" + suffix + "StaffDirectoryAccount")
                .Produces<StaffAccountDetail>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            var members = endpoints.MapGroup(web ? "/api/v1/staff/web/members" : "/api/v1/staff/members").WithTags("StaffMembers")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageStaff, web));
            members.MapGet("", ListStaff).WithName("List" + suffix + "StaffMembers")
                .Produces<StaffMemberSummary[]>().ProducesProblem(401).ProducesProblem(403);
        }
        return endpoints;
    }

    private static (Guid Actor, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }

    private static async Task<IResult> ListPublic(string? q, string? city, Guid? after, int? limit, HttpContext c,
        IPublicOrganizationDirectory directory, CancellationToken ct)
    {
        c.Response.Headers.CacheControl = "no-store";
        var size = limit ?? 20;
        if (!DirectoryPolicy.ValidQuery(q) || !DirectoryPolicy.ValidQuery(city) || after == Guid.Empty || size is < 1 or > 50)
            return Results.Problem(statusCode: 400);
        return Results.Ok(await directory.ListAsync(q, city, after, size, ct));
    }

    private static async Task<IResult> ReadPublic(Guid id, HttpContext c, IPublicOrganizationDirectory directory, CancellationToken ct)
    {
        c.Response.Headers.CacheControl = "no-store";
        var row = id == Guid.Empty ? null : await directory.ReadAsync(id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }

    private static async Task<IResult> ListAccounts(string? q, string? kind, string? state, Guid? after, int? limit, HttpContext c,
        IAdministrationDirectory directory, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        var size = limit ?? 20;
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (!DirectoryPolicy.ValidQuery(q) || !DirectoryPolicy.ValidKind(kind) || !DirectoryPolicy.ValidState(state) ||
            after == Guid.Empty || size is < 1 or > 50) return Results.Problem(statusCode: 400);
        var page = await directory.ListAccountsAsync(actor, session, q, kind, state, after, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }

    private static async Task<IResult> ReadAccount(Guid id, HttpContext c, IAdministrationDirectory directory, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var row = await directory.ReadAccountAsync(actor, session, id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }

    private static async Task<IResult> ListStaff(HttpContext c, IAdministrationDirectory directory, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await directory.ListStaffAsync(actor, session, ct);
        return rows is null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }
}
