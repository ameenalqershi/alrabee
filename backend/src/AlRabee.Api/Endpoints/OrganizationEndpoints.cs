using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Application.Organizations;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Organizations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class OrganizationEndpoints
{
    public sealed record OrganizationInput(string? Name, string? ContactEmail, string? ContactPhone, string? City, string? Website,
        string? Sector = null, string? Summary = null, bool? PublicListing = null);
    public sealed record OrganizationUpdate(long Version, string? Name, string? ContactEmail, string? ContactPhone, string? City, string? Website,
        string? Sector = null, string? Summary = null, bool? PublicListing = null);
    public sealed record ReviewInput(long Version, string? Status, string? Reason);

    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var employers = endpoints.MapGroup(web ? "/api/v1/web/employer/organizations" : "/api/v1/employer/organizations")
                .WithTags("EmployerOrganizations").RequireAuthorization(web ? "EmployerWeb" : "EmployerBearer");
            employers.MapGet("", List).WithName("List" + suffix + "EmployerOrganizations")
                .Produces<OrganizationSnapshot[]>().ProducesProblem(401).ProducesProblem(403);
            employers.MapPost("", Create).WithName("Create" + suffix + "EmployerOrganization")
                .Produces<OrganizationSnapshot>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);
            employers.MapPut("/{id:guid}", Update).WithName("Update" + suffix + "EmployerOrganization")
                .Produces<OrganizationSnapshot>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/organizations" : "/api/v1/staff/organizations")
                .WithTags("StaffOrganizations").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReviewOrganizations, web));
            staff.MapGet("", ListForReview).WithName("List" + suffix + "StaffOrganizations")
                .Produces<OrganizationSnapshot[]>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            staff.MapPost("/{id:guid}/review", Review).WithName("Review" + suffix + "StaffOrganization")
                .Produces<OrganizationSnapshot>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        }
        return endpoints;
    }

    private static Guid Actor(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    private static Guid Session(HttpContext context) => Guid.Parse(context.User.FindFirstValue("session_id")!);

    private static async Task<bool> Mutation(HttpContext context, IAntiforgery antiforgery)
    {
        if (!context.Request.IsHttps) return false;
        if (context.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme)
            return await StaffWebBoundary.ValidateMutation(context, antiforgery);
        if (context.User.Identity?.AuthenticationType != PublicSessionAuthentication.WebScheme) return true;
        var options = context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value;
        if (!options.Enabled || context.Request.Headers.Origin.Count != 1 ||
            !string.Equals(context.Request.Headers.Origin.ToString(), options.Origin, StringComparison.Ordinal) ||
            context.Request.Headers["X-CSRF-TOKEN"].Count != 1) return false;
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static async Task<IResult> List(HttpContext context, IOrganizations organizations, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await organizations.ListOwnedAsync(actor, ct);
        return rows is null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }

    private static async Task<IResult> Create(OrganizationInput request, HttpContext context, IOrganizations organizations,
        IAntiforgery antiforgery, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!await Mutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        var details = OrganizationDetails.Create(request.Name, request.ContactEmail, request.ContactPhone, request.City, request.Website,
            request.Sector, request.Summary, request.PublicListing ?? false);
        if (details.IsFailure) return Results.Problem(statusCode: 400);
        return Response(await organizations.CreateAsync(actor, details.Value, ct), 201);
    }

    private static async Task<IResult> Update(Guid id, OrganizationUpdate request, HttpContext context, IOrganizations organizations,
        IAntiforgery antiforgery, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!await Mutation(context, antiforgery) || request.Version <= 0 || request.Version == long.MaxValue)
            return Results.Problem(statusCode: 400);
        var details = OrganizationDetails.Create(request.Name, request.ContactEmail, request.ContactPhone, request.City, request.Website,
            request.Sector, request.Summary, request.PublicListing ?? false);
        if (details.IsFailure) return Results.Problem(statusCode: 400);
        return Response(await organizations.UpdateAsync(actor, id, request.Version, details.Value, ct));
    }

    private static async Task<IResult> ListForReview(Guid? after, HttpContext context, IOrganizations organizations, CancellationToken ct)
    {
        var actor = Actor(context);
        var rows = await organizations.ListForReviewAsync(actor, Session(context), after, ct);
        return rows is null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }

    private static async Task<IResult> Review(Guid id, ReviewInput request, HttpContext context, IOrganizations organizations,
        IAntiforgery antiforgery, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!await Mutation(context, antiforgery) || request.Version <= 0 || request.Version == long.MaxValue ||
            request.Status is not ("Pending" or "Verified" or "Suspended") || !OrganizationReviewPolicy.ValidReason(request.Reason))
            return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        return Response(await organizations.ReviewAsync(actor, Session(context), id, request.Version, request.Status, request.Reason!, ct));
    }

    private static IResult Response(OrganizationResult result, int status = 200) =>
        result.Outcome == OrganizationOutcome.Saved ? Results.Json(result.Organization, statusCode: status) :
        Results.Problem(statusCode: result.Outcome switch
        {
            OrganizationOutcome.Invalid => 400,
            OrganizationOutcome.Forbidden => 403,
            OrganizationOutcome.NotFound => 404,
            _ => 409
        });
}
