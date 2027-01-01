using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Jobs;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Jobs;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class StaffJobEndpoints
{
    public sealed record DetailsInput(string? Title, string? Description, string? City, string? EmploymentType, DateTimeOffset? ExpiresAt, string? Category = null, int? MinimumExperienceYears = null, string? WorkMode = null);
    public sealed record CreateInput(Guid StaffingRequestId, DetailsInput? Details, string? Reason);
    public sealed record EditInput(long Revision, DetailsInput? Details, string? Reason);
    public sealed record DecisionInput(long Revision, string? Command, string? Reason);
    // Applications are opened through their advertisement, so managing them includes reading it.
    private static readonly StaffPermission[] ReadGrants = [StaffPermission.PrepareJob, StaffPermission.EditJob, StaffPermission.PublishJob, StaffPermission.CloseJob, StaffPermission.ManageApplications];

    public static IEndpointRouteBuilder MapStaffJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/staff/web/jobs" : "/api/v1/staff/jobs")
                .WithTags("StaffJobs").RequireAuthorization(web ? StaffAuthenticationHandler.WebPolicy : StaffAuthenticationHandler.Policy);
            group.MapGet("", List).WithName("List" + suffix + "StaffJobs").Produces<JobSnapshot[]>().ProducesProblem(401).ProducesProblem(403);
            group.MapGet("/{id:guid}", Read).WithName("Read" + suffix + "StaffJob").Produces<JobSnapshot>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapGet("/{id:guid}/history", History).WithName("History" + suffix + "StaffJob").Produces<JobHistoryItem[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapPost("", Create).WithName("Create" + suffix + "StaffJob")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.PrepareJob, web))
                .Produces<JobSnapshot>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            group.MapPut("/{id:guid}", Edit).WithName("Edit" + suffix + "StaffJob")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.EditJob, web))
                .Produces<JobSnapshot>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            group.MapPost("/{id:guid}/decisions", Decide).WithName("Decide" + suffix + "StaffJob")
                .Produces<JobSnapshot>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        }
        return endpoints;
    }

    private static (Guid Actor, Guid Session) Identity(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(context.User.FindFirstValue("session_id")!));
    }

    private static bool Has(HttpContext context, StaffPermission permission) => context.User.HasClaim("staff_permission", permission.ToString());
    private static bool CanRead(HttpContext context) => ReadGrants.Any(p => Has(context, p));
    private static Task<bool> Mutation(HttpContext context, IAntiforgery antiforgery) =>
        context.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme
            ? StaffWebBoundary.ValidateMutation(context, antiforgery) : Task.FromResult(context.Request.IsHttps);

    private static JobDetails? Details(DetailsInput? input, TimeProvider clock)
    {
        if (input is null) return null;
        var result = JobDetails.Create(input.Title, input.Description, input.City, input.EmploymentType, input.ExpiresAt, clock.GetUtcNow(), input.Category, input.MinimumExperienceYears, input.WorkMode);
        return result.IsSuccess ? result.Value : null;
    }

    private static async Task<IResult> Create(CreateInput input, HttpContext context, IStaffJobs jobs, TimeProvider clock, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!await Mutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        var (actor, session) = Identity(context);
        if (input.StaffingRequestId == Guid.Empty || !JobLifecycle.ValidReason(input.Reason) || Details(input.Details, clock) is not { } details)
            return Results.Problem(statusCode: 400);
        return Response(await jobs.CreateAsync(actor, session, input.StaffingRequestId, details, input.Reason!, ct), 201);
    }

    private static async Task<IResult> Edit(Guid id, EditInput input, HttpContext context, IStaffJobs jobs, TimeProvider clock, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!await Mutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        var (actor, session) = Identity(context);
        if (input.Revision < 0 || !JobLifecycle.ValidReason(input.Reason) || Details(input.Details, clock) is not { } details)
            return Results.Problem(statusCode: 400);
        return Response(await jobs.EditAsync(actor, session, id, input.Revision, details, input.Reason!, ct));
    }

    private static async Task<IResult> Decide(Guid id, DecisionInput input, HttpContext context, IStaffJobs jobs, IAntiforgery antiforgery, CancellationToken ct)
    {
        if (!await Mutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        var (actor, session) = Identity(context);
        if (!Enum.TryParse<JobCommand>(input.Command, false, out var command) || command.ToString() != input.Command ||
            JobLifecycle.RequiredPermission(command) is not { } permission || input.Revision < 0 || !JobLifecycle.ValidReason(input.Reason))
            return Results.Problem(statusCode: 400);
        if (!Has(context, permission)) return Results.Problem(statusCode: 403);
        return Response(await jobs.ChangeAsync(actor, session, id, input.Revision, command, input.Reason!, ct));
    }

    private static async Task<IResult> List(Guid? after, HttpContext context, IStaffJobs jobs, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!CanRead(context)) return Results.Problem(statusCode: 403);
        var rows = await jobs.ListAsync(actor, session, after, ct);
        return rows is null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }

    private static async Task<IResult> Read(Guid id, HttpContext context, IStaffJobs jobs, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!CanRead(context)) return Results.Problem(statusCode: 403);
        var row = await jobs.ReadAsync(actor, session, id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }

    private static async Task<IResult> History(Guid id, HttpContext context, IStaffJobs jobs, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!CanRead(context)) return Results.Problem(statusCode: 403);
        var rows = await jobs.HistoryAsync(actor, session, id, ct);
        return rows is null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }

    private static IResult Response(JobResult result, int code = 200) =>
        result.Outcome == JobOutcome.Saved ? Results.Json(result.Job, statusCode: code) : Results.Problem(statusCode: result.Outcome switch
        {
            JobOutcome.Invalid => 400,
            JobOutcome.Forbidden => 403,
            JobOutcome.NotFound => 404,
            _ => 409
        });
}
