using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Moderation;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Moderation;
using Microsoft.AspNetCore.Antiforgery;
namespace AlRabee.Api.Endpoints;

internal static class ModerationEndpoints
{
    public sealed record SubmitInput(Guid ReportId, string? Category, string? Description);
    public sealed record DecisionInput(long? Revision, string? Command, string? Reason);
    public sealed record AccountInput(long? Revision, bool? Suspended, string? Reason);
    public static IEndpointRouteBuilder MapModeration(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var pub = endpoints.MapGroup(web ? "/api/v1/web/reports" : "/api/v1/reports").WithTags("Reports")
                .RequireAuthorization(web ? PublicSessionAuthentication.WebPolicy : PublicSessionAuthentication.Policy);
            pub.MapPost("/jobs/{job:guid}", Submit).WithName("Submit" + suffix + "JobReport").Produces<ReportReceipt>(201).Produces<ReportReceipt>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(429);
            pub.MapGet("/{id:guid}", Own).WithName("Read" + suffix + "OwnReport").Produces<ReportReceipt>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/reports" : "/api/v1/staff/reports").WithTags("StaffReports")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReviewReports, web));
            staff.MapGet("", List).WithName("List" + suffix + "Reports").Produces<ReportPage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            staff.MapPost("/{id:guid}/decisions", Decide).WithName("Decide" + suffix + "Report").Produces<ReportReceipt>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
            staff.MapGet("/{id:guid}/history", History).WithName("History" + suffix + "Report").Produces<ModerationDecision[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            var accounts = endpoints.MapGroup(web ? "/api/v1/staff/web/accounts" : "/api/v1/staff/accounts").WithTags("StaffAccounts")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageUsers, web));
            accounts.MapGet("/{id:guid}/moderation", Account).WithName("Read" + suffix + "AccountModeration").Produces<AccountState>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            accounts.MapPut("/{id:guid}/moderation", ChangeAccount).WithName("Change" + suffix + "AccountModeration").Produces<AccountState>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        }
        return endpoints;
    }
    private static (Guid Actor, Guid Session) Identity(HttpContext c)
    {
        c.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(c.User.FindFirstValue("session_id")!));
    }
    private static Task<bool> Mutation(HttpContext c, IAntiforgery a) =>
        c.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme ? StaffWebBoundary.ValidateMutation(c, a) : SavedJobEndpoints.ValidMutation(c, a);
    private static async Task<IResult> Submit(Guid job, SubmitInput input, HttpContext c, IPlatformModeration service, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (!await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var r = await service.SubmitAsync(actor, session, job, input.ReportId, input.Category, input.Description, ct);
        return r.Outcome == ModerationOutcome.Saved ? Results.Json(r.Receipt, statusCode: 201) : Response(r.Outcome, r.Receipt);
    }
    private static async Task<IResult> Own(Guid id, HttpContext c, IPlatformModeration service, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var row = await service.ReadOwnAsync(actor, session, id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }
    private static async Task<IResult> List(string? status, Guid? after, int? limit, HttpContext c, IPlatformModeration service, CancellationToken ct)
    {
        var (actor, session) = Identity(c); var size = limit ?? 20;
        if (!ModerationPolicy.ValidStatus(status) || after == Guid.Empty || size is < 1 or > 50) return Results.Problem(statusCode: 400);
        var page = await service.ListReportsAsync(actor, session, status, after, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }
    private static async Task<IResult> Decide(Guid id, DecisionInput input, HttpContext c, IPlatformModeration service, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (input.Revision is null || !await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var r = await service.DecideAsync(actor, session, id, input.Revision.Value, input.Command, input.Reason, ct);
        return Response(r.Outcome, r.Receipt);
    }
    private static async Task<IResult> History(Guid id, HttpContext c, IPlatformModeration service, CancellationToken ct)
    {
        var (actor, session) = Identity(c); var rows = await service.ReportHistoryAsync(actor, session, id, ct);
        return rows is null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
    private static async Task<IResult> Account(Guid id, HttpContext c, IPlatformModeration service, CancellationToken ct)
    {
        var (actor, session) = Identity(c); var row = await service.ReadAccountAsync(actor, session, id, ct);
        return row is null ? Results.Problem(statusCode: 404) : Results.Ok(row);
    }
    private static async Task<IResult> ChangeAccount(Guid id, AccountInput input, HttpContext c, IPlatformModeration service, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (input.Revision is null || input.Suspended is null || !await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var r = await service.ChangeAccountAsync(actor, session, id, input.Revision.Value, input.Suspended.Value, input.Reason, ct);
        return Response(r.Outcome, r.Account);
    }
    private static IResult Response(ModerationOutcome outcome, object? payload) => outcome switch
    {
        ModerationOutcome.Saved or ModerationOutcome.Replayed => Results.Ok(payload),
        ModerationOutcome.Forbidden => Results.Problem(statusCode: 403),
        ModerationOutcome.NotFound => Results.Problem(statusCode: 404),
        ModerationOutcome.Conflict => Results.Problem(statusCode: 409),
        ModerationOutcome.Quota => Results.Problem(statusCode: 429),
        _ => Results.Problem(statusCode: 400)
    };
}
