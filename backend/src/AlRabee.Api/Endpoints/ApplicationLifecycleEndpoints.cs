using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class ApplicationLifecycleEndpoints
{
    public sealed record DecisionInput(long? Revision, string? Command, string? Reason);
    public sealed record WithdrawInput(long? Revision);

    public static IEndpointRouteBuilder MapApplicationLifecycle(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/applications" : "/api/v1/staff/applications")
                .WithTags("StaffApplications").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageApplications, web));
            staff.MapGet("/{id:guid}", ReadStaff).WithName("Read" + suffix + "StaffApplication").Produces<ApplicationState>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            staff.MapGet("/{id:guid}/history", StaffHistory).WithName("History" + suffix + "StaffApplication").Produces<StaffApplicationHistory[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            staff.MapPost("/{id:guid}/decisions", Decide).WithName("Decide" + suffix + "StaffApplication").Produces<ApplicationState>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            var candidate = endpoints.MapGroup(web ? "/api/v1/web/candidate/applications" : "/api/v1/candidate/applications")
                .WithTags("CandidateApplications").RequireAuthorization(web ? "CandidateWeb" : "CandidateBearer");
            candidate.MapGet("", ListCandidate).WithName("List" + suffix + "CandidateApplications")
                .Produces<CandidateApplicationPage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            candidate.MapGet("/{id:guid}", ReadCandidate).WithName("Read" + suffix + "CandidateApplication").Produces<ApplicationState>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            candidate.MapGet("/{id:guid}/history", CandidateHistory).WithName("History" + suffix + "CandidateApplication").Produces<CandidateApplicationHistory[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            candidate.MapPost("/{id:guid}/withdraw", Withdraw).WithName("Withdraw" + suffix + "CandidateApplication").Produces<ApplicationState>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        }
        return endpoints;
    }

    private static (Guid Actor, Guid Session) Identity(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(context.User.FindFirstValue("session_id")!));
    }

    private static async Task<IResult> ListCandidate(string? status, DateTimeOffset? beforeCreatedAt, Guid? beforeId, int? limit,
        HttpContext context, IApplicationLifecycle service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var size = limit ?? 20;
        if (size is < 1 or > 50 || (status is not null && !ApplicationLifecycle.IsStatus(status)) ||
            beforeCreatedAt.HasValue != beforeId.HasValue || beforeId == Guid.Empty)
            return Results.Problem(statusCode: 400);
        var page = await service.ListCandidateAsync(actor, session, status, beforeCreatedAt?.ToUniversalTime(), beforeId, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }

    private static async Task<IResult> Read(Guid id, bool candidate, HttpContext context, IApplicationLifecycle service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        return Response(await service.ReadAsync(actor, session, id, candidate, ct));
    }
    private static Task<IResult> ReadStaff(Guid id, HttpContext context, IApplicationLifecycle service, CancellationToken ct) => Read(id, false, context, service, ct);
    private static Task<IResult> ReadCandidate(Guid id, HttpContext context, IApplicationLifecycle service, CancellationToken ct) => Read(id, true, context, service, ct);
    private static async Task<IResult> StaffHistory(Guid id, HttpContext context, IApplicationLifecycle service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        var history = await service.StaffHistoryAsync(actor, session, id, ct);
        return history is null ? Results.Problem(statusCode: 404) : Results.Ok(history);
    }
    private static async Task<IResult> CandidateHistory(Guid id, HttpContext context, IApplicationLifecycle service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var history = await service.CandidateHistoryAsync(actor, session, id, ct);
        return history is null ? Results.Problem(statusCode: 404) : Results.Ok(history);
    }
    private static async Task<IResult> Decide(Guid id, DecisionInput input, HttpContext context, IAntiforgery antiforgery, IApplicationLifecycle service, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var valid = context.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme
            ? await StaffWebBoundary.ValidateMutation(context, antiforgery) : context.Request.IsHttps;
        if (!valid) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        var (actor, session) = Identity(context);
        if (id == Guid.Empty || input.Revision is null or < 0 or long.MaxValue ||
            !Enum.TryParse<ApplicationCommand>(input.Command, out var command) || command.ToString() != input.Command ||
            command == ApplicationCommand.Withdraw || !ApplicationLifecycle.ValidStaffReason(input.Reason))
            return Results.Problem(statusCode: 400);
        return Response(await service.ChangeAsync(actor, session, id, input.Revision.Value, command, input.Reason, false, ct));
    }
    private static async Task<IResult> Withdraw(Guid id, WithdrawInput input, HttpContext context, IAntiforgery antiforgery, IApplicationLifecycle service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        if (id == Guid.Empty || input.Revision is null or < 0 or long.MaxValue || !await SavedJobEndpoints.ValidMutation(context, antiforgery))
            return Results.Problem(statusCode: 400);
        return Response(await service.ChangeAsync(actor, session, id, input.Revision.Value, ApplicationCommand.Withdraw, null, true, ct));
    }
    private static IResult Response(LifecycleResult result) => result.Outcome switch
    {
        LifecycleOutcome.Saved => Results.Ok(result.State),
        LifecycleOutcome.Forbidden => Results.Problem(statusCode: 403),
        LifecycleOutcome.NotFound => Results.Problem(statusCode: 404),
        LifecycleOutcome.Conflict => Results.Problem(statusCode: 409),
        _ => Results.Problem(statusCode: 400)
    };
}
