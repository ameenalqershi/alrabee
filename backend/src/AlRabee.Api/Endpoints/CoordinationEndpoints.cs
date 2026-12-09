using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Coordination;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Antiforgery;
namespace AlRabee.Api.Endpoints;

internal static class CoordinationEndpoints
{
    public sealed record SendInput(Guid Id, string? Body);
    public sealed record ChangeInput(long? Revision, string? Command);
    public static IEndpointRouteBuilder MapCoordination(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var employer = endpoints.MapGroup(web ? "/api/v1/web/employer/staffing-requests" : "/api/v1/employer/staffing-requests")
                .WithTags("StaffingMessages").RequireAuthorization(web ? "EmployerWeb" : "EmployerBearer");
            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/staffing-requests" : "/api/v1/staff/staffing-requests")
                .WithTags("StaffingMessages").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReviewStaffing, web));
            employer.MapGet("/{id:guid}/messages", EmployerMessages).WithName("Read" + suffix + "EmployerMessages").Produces<MessagePage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            employer.MapPost("/{id:guid}/messages", EmployerSend).WithName("Send" + suffix + "EmployerMessage").Produces<StaffingMessage>(201).Produces<StaffingMessage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(429);
            staff.MapGet("/{id:guid}/messages", StaffMessages).WithName("Read" + suffix + "StaffMessages").Produces<MessagePage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            staff.MapPost("/{id:guid}/messages", StaffSend).WithName("Send" + suffix + "StaffMessage").Produces<StaffingMessage>(201).Produces<StaffingMessage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(429);
            staff.MapGet("/incoming-messages", Incoming).WithName("Read" + suffix + "IncomingMessages").Produces<MessagePage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            var candidate = endpoints.MapGroup(web ? "/api/v1/web/candidate/applications" : "/api/v1/candidate/applications")
                .WithTags("Interviews").RequireAuthorization(web ? "CandidateWeb" : "CandidateBearer");
            var coordinator = endpoints.MapGroup(web ? "/api/v1/staff/web/applications" : "/api/v1/staff/applications")
                .WithTags("Interviews").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.CoordinateInterviews, web));
            candidate.MapGet("/{id:guid}/interviews", CandidateInterviews).WithName("Read" + suffix + "CandidateInterviews").Produces<InterviewItem[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            coordinator.MapGet("/{id:guid}/interviews", StaffInterviews).WithName("Read" + suffix + "StaffInterviews").Produces<InterviewItem[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            coordinator.MapPost("/{id:guid}/interviews", Invite).WithName("Invite" + suffix + "Interview").Produces<InterviewItem>(201).Produces<InterviewItem>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            candidate.MapPost("/{id:guid}/interviews/{interview:guid}/response", Respond).WithName("Respond" + suffix + "Interview").Produces<InterviewItem>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            coordinator.MapPost("/{id:guid}/interviews/{interview:guid}/decision", Decide).WithName("Decide" + suffix + "Interview").Produces<InterviewItem>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            candidate.MapGet("/{id:guid}/interviews/{interview:guid}/history", CandidateHistory).WithName("Read" + suffix + "CandidateInterviewHistory").Produces<InterviewHistory[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            coordinator.MapGet("/{id:guid}/interviews/{interview:guid}/history", StaffHistory).WithName("Read" + suffix + "StaffInterviewHistory").Produces<InterviewHistory[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            coordinator.MapGet("/interview-queue", Queue).WithName("Read" + suffix + "InterviewQueue").Produces<InterviewItem[]>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        }
        return endpoints;
    }
    private static (Guid Actor, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }
    private static async Task<bool> Mutation(HttpContext c, IAntiforgery a) => c.Request.IsHttps &&
        (c.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme ? await StaffWebBoundary.ValidateMutation(c, a) : await SavedJobEndpoints.ValidMutation(c, a));
    private static Task<IResult> EmployerMessages(Guid id, Guid? after, int? limit, HttpContext c, ICoordination s, CancellationToken ct) => Messages(id, after, limit, false, c, s, ct);
    private static Task<IResult> StaffMessages(Guid id, Guid? after, int? limit, HttpContext c, ICoordination s, CancellationToken ct) => Messages(id, after, limit, true, c, s, ct);
    private static async Task<IResult> Messages(Guid id, Guid? after, int? limit, bool staff, HttpContext c, ICoordination s, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (after == Guid.Empty || limit is < 1 or > 50) return Results.Problem(statusCode: 400);
        var rows = await s.MessagesAsync(a, session, id, staff, after, limit ?? 20, ct);
        return rows == null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
    private static Task<IResult> EmployerSend(Guid id, SendInput input, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct) => Send(id, input, false, c, s, f, ct);
    private static Task<IResult> StaffSend(Guid id, SendInput input, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct) => Send(id, input, true, c, s, f, ct);
    private static async Task<IResult> Send(Guid id, SendInput input, bool staff, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!await Mutation(c, f)) return Results.Problem(statusCode: 400);
        return Result(await s.SendAsync(a, session, id, staff, input.Id, input.Body, ct), 201);
    }
    private static async Task<IResult> Incoming(Guid? after, int? limit, HttpContext c, ICoordination s, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (after == Guid.Empty || limit is < 1 or > 50) return Results.Problem(statusCode: 400);
        var rows = await s.IncomingAsync(a, session, after, limit ?? 20, ct); return rows == null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }
    private static Task<IResult> CandidateInterviews(Guid id, HttpContext c, ICoordination s, CancellationToken ct) => Interviews(id, false, c, s, ct);
    private static Task<IResult> StaffInterviews(Guid id, HttpContext c, ICoordination s, CancellationToken ct) => Interviews(id, true, c, s, ct);
    private static async Task<IResult> Interviews(Guid id, bool staff, HttpContext c, ICoordination s, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await s.InterviewsAsync(a, session, id, staff, ct); return rows == null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
    private static async Task<IResult> Invite(Guid id, InterviewInput input, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!await Mutation(c, f)) return Results.Problem(statusCode: 400);
        return Result(await s.InviteAsync(a, session, id, input, ct), 201);
    }
    private static Task<IResult> Respond(Guid id, Guid interview, ChangeInput input, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct) => Change(id, interview, input, false, c, s, f, ct);
    private static Task<IResult> Decide(Guid id, Guid interview, ChangeInput input, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct) => Change(id, interview, input, true, c, s, f, ct);
    private static async Task<IResult> Change(Guid id, Guid interview, ChangeInput input, bool staff, HttpContext c, ICoordination s, IAntiforgery f, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (input.Revision == null || !await Mutation(c, f)) return Results.Problem(statusCode: 400);
        return Result(await s.ChangeAsync(a, session, id, interview, staff, input.Revision.Value, input.Command, ct), 200);
    }
    private static Task<IResult> CandidateHistory(Guid id, Guid interview, HttpContext c, ICoordination s, CancellationToken ct) => History(id, interview, false, c, s, ct);
    private static Task<IResult> StaffHistory(Guid id, Guid interview, HttpContext c, ICoordination s, CancellationToken ct) => History(id, interview, true, c, s, ct);
    private static async Task<IResult> History(Guid id, Guid interview, bool staff, HttpContext c, ICoordination s, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var rows = await s.HistoryAsync(a, session, id, interview, staff, ct); return rows == null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
    private static async Task<IResult> Queue(string? status, Guid? after, HttpContext c, ICoordination s, CancellationToken ct)
    {
        var (a, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        if (after == Guid.Empty || status is not (null or "Invited" or "Confirmed" or "Declined" or "Cancelled" or "Completed")) return Results.Problem(statusCode: 400);
        var rows = await s.InterviewQueueAsync(a, session, status, after, ct); return rows == null ? Results.Problem(statusCode: 403) : Results.Ok(rows);
    }
    private static IResult Result<T>(CoordinationResult<T> r, int code) where T : class => r.Outcome switch
    {
        CoordinationOutcome.Saved => Results.Json(r.Item, statusCode: code),
        CoordinationOutcome.Replayed => Results.Ok(r.Item),
        CoordinationOutcome.Forbidden => Results.Problem(statusCode: 403),
        CoordinationOutcome.NotFound => Results.Problem(statusCode: 404),
        CoordinationOutcome.Conflict => Results.Problem(statusCode: 409),
        CoordinationOutcome.Quota => Results.Problem(statusCode: 429),
        _ => Results.Problem(statusCode: 400)
    };
}
