using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Application.Staffing;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Staffing;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class StaffingEndpoints
{
    public sealed record DetailsInput(string? Title, int Headcount, string? City, string? EmploymentType, string? Requirements, string? WorkMode = null);
    public sealed record SubmitInput(Guid OrganizationId, DetailsInput? Details);
    public sealed record ChangeInput(long Revision, string? Command, string? Reason, DetailsInput? Details);

    public static IEndpointRouteBuilder MapStaffingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var employer = endpoints.MapGroup(web ? "/api/v1/web/employer/staffing-requests" : "/api/v1/employer/staffing-requests")
                .WithTags("EmployerStaffing").RequireAuthorization(web ? "EmployerWeb" : "EmployerBearer");
            employer.MapGet("", ListEmployer).WithName("List" + suffix + "EmployerStaffing").Produces<StaffingSnapshot[]>().ProducesProblem(401).ProducesProblem(403);
            employer.MapGet("/{id:guid}", ReadEmployer).WithName("Read" + suffix + "EmployerStaffing").Produces<StaffingSnapshot>().ProducesProblem(401).ProducesProblem(404);
            employer.MapPost("", Submit).WithName("Submit" + suffix + "Staffing").Produces<StaffingSnapshot>(201).Produces<StaffingSnapshot>()
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            employer.MapPost("/{id:guid}/actions", ChangeEmployer).WithName("Change" + suffix + "EmployerStaffing").Produces<StaffingSnapshot>()
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/staffing-requests" : "/api/v1/staff/staffing-requests")
                .WithTags("StaffStaffing").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReviewStaffing, web));
            staff.MapGet("", ListStaff).WithName("List" + suffix + "StaffStaffing").Produces<StaffingSnapshot[]>().ProducesProblem(401).ProducesProblem(403);
            staff.MapGet("/{id:guid}", ReadStaff).WithName("Read" + suffix + "StaffStaffing").Produces<StaffingSnapshot>().ProducesProblem(401).ProducesProblem(404);
            staff.MapPost("/{id:guid}/decisions", ChangeStaff).WithName("Decide" + suffix + "Staffing").Produces<StaffingSnapshot>()
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            staff.MapGet("/{id:guid}/history", History).WithName("History" + suffix + "Staffing").Produces<StaffingHistoryItem[]>()
                .ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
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

    private static StaffingDetails? Details(DetailsInput? input)
    {
        if (input is null) return null;
        var validated = StaffingDetails.Create(input.Title, input.Headcount, input.City, input.EmploymentType, input.Requirements, input.WorkMode);
        return validated.IsSuccess ? validated.Value : null;
    }

    private static async Task<IResult> Submit(SubmitInput input, HttpContext context, IStaffingRequests requests, IAntiforgery antiforgery, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!await Mutation(context, antiforgery) || input.OrganizationId == Guid.Empty ||
            context.Request.Headers["Idempotency-Key"].Count != 1 || Details(input.Details) is not { } details)
            return Results.Problem(statusCode: 400);
        return Response(await requests.SubmitAsync(actor, input.OrganizationId, context.Request.Headers["Idempotency-Key"].ToString(), details, ct), 201);
    }

    private static Task<IResult> ListEmployer(Guid? organization, Guid? after, HttpContext context, IStaffingRequests requests, CancellationToken ct) =>
        List(context, requests, false, organization, after, ct);
    private static Task<IResult> ListStaff(Guid? organization, Guid? after, HttpContext context, IStaffingRequests requests, CancellationToken ct) =>
        List(context, requests, true, organization, after, ct);

    private static async Task<IResult> List(HttpContext context, IStaffingRequests requests, bool staff, Guid? organization, Guid? after, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await requests.ListAsync(actor, staff ? Session(context) : null, organization, after, ct);
        return rows is null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }

    private static Task<IResult> ReadEmployer(Guid id, HttpContext context, IStaffingRequests requests, CancellationToken ct) =>
        Read(id, context, requests, false, ct);
    private static Task<IResult> ReadStaff(Guid id, HttpContext context, IStaffingRequests requests, CancellationToken ct) =>
        Read(id, context, requests, true, ct);

    private static async Task<IResult> Read(Guid id, HttpContext context, IStaffingRequests requests, bool staff, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var row = await requests.ReadAsync(actor, staff ? Session(context) : null, id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }

    private static Task<IResult> ChangeEmployer(Guid id, ChangeInput input, HttpContext context, IStaffingRequests requests,
        IAntiforgery antiforgery, CancellationToken ct) => Change(id, input, context, requests, antiforgery, false, ct);
    private static Task<IResult> ChangeStaff(Guid id, ChangeInput input, HttpContext context, IStaffingRequests requests,
        IAntiforgery antiforgery, CancellationToken ct) => Change(id, input, context, requests, antiforgery, true, ct);

    private static async Task<IResult> Change(Guid id, ChangeInput input, HttpContext context, IStaffingRequests requests,
        IAntiforgery antiforgery, bool staff, CancellationToken ct)
    {
        var actor = Actor(context);
        if (!await Mutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        if (!Enum.TryParse<StaffingCommand>(input.Command, false, out var command) || !Enum.IsDefined(command) ||
            command.ToString() != input.Command || !StaffingLifecycle.ValidReason(input.Reason) || input.Revision < 0)
            return Results.Problem(statusCode: 400);
        if (staff == (command is StaffingCommand.Clarify or StaffingCommand.RequestCancellation))
            return Results.Problem(statusCode: 403);
        var details = Details(input.Details);
        if ((command == StaffingCommand.Clarify && details is null) || (command != StaffingCommand.Clarify && input.Details is not null))
            return Results.Problem(statusCode: 400);
        return Response(await requests.ChangeAsync(actor, staff ? Session(context) : null, id, input.Revision, command, input.Reason!, details, ct));
    }

    private static async Task<IResult> History(Guid id, HttpContext context, IStaffingRequests requests, CancellationToken ct)
    {
        var actor = Actor(context);
        var history = await requests.HistoryAsync(actor, Session(context), id, ct);
        return history is null ? Results.Problem(statusCode: 404) : Results.Ok(history);
    }

    private static IResult Response(StaffingResult result, int code = 200) => result.Outcome switch
    {
        StaffingOutcome.Saved => Results.Json(result.Request, statusCode: code),
        StaffingOutcome.Replayed => Results.Ok(result.Request),
        _ => Results.Problem(statusCode: result.Outcome switch
        {
            StaffingOutcome.Invalid => 400,
            StaffingOutcome.Forbidden => 403,
            StaffingOutcome.NotFound => 404,
            _ => 409
        })
    };
}
