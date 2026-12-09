using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Privacy;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Antiforgery;
namespace AlRabee.Api.Endpoints;

internal static class PrivacyEndpoints
{
    public sealed record ErasureInput(Guid RequestId);
    public sealed record DecisionInput(long? Revision, bool? Approve, string? Reason);
    public sealed record TicketInput(string? Ticket);
    public static IEndpointRouteBuilder MapPrivacy(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/web/privacy" : "/api/v1/privacy").WithTags("Privacy").RequireAuthorization(web ? PublicSessionAuthentication.WebPolicy : PublicSessionAuthentication.Policy);
            group.MapGet("/export", Export).WithName("Export" + suffix + "PersonalData").Produces(200, contentType: "application/json").ProducesProblem(401).ProducesProblem(403);
            group.MapPost("/erasure-requests", Request).WithName("Request" + suffix + "Erasure").Produces<PrivacyReceipt>(201).Produces<PrivacyReceipt>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);
            group.MapGet("/erasure-requests/{id:guid}", Read).WithName("Read" + suffix + "Erasure").Produces<PrivacyReceipt>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapPost("/cvs/{id:guid}/ticket", Issue).WithName("Issue" + suffix + "CvTicket").Produces<CvTicket>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapPost("/cvs/redeem", Redeem).WithName("Redeem" + suffix + "CvTicket").Produces(200, contentType: "application/pdf").ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            var staff = endpoints.MapGroup(web ? "/api/v1/staff/web/privacy" : "/api/v1/staff/privacy").WithTags("StaffPrivacy").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManagePrivacy, web));
            staff.MapGet("/erasure-requests", List).WithName("List" + suffix + "ErasureRequests").Produces<StaffPrivacyReceipt[]>().ProducesProblem(401).ProducesProblem(403);
            staff.MapPost("/erasure-requests/{id:guid}/decision", Decide).WithName("Decide" + suffix + "Erasure").Produces<PrivacyReceipt>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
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
    private static async Task<IResult> Export(HttpContext c, IPrivacyService s, CancellationToken ct)
    {
        var (actor, session) = Identity(c);
        if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var file = await s.ExportAsync(actor, session, ct);
        return file == null ? Results.Problem(statusCode: 403) : Results.File(file.Content, "application/json", fileDownloadName: "personal-data.json");
    }
    private static async Task<IResult> Request(ErasureInput input, HttpContext c, IPrivacyService s, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var r = await s.RequestAsync(actor, session, input.RequestId, ct); return Response(r, 201);
    }
    private static async Task<IResult> Read(Guid id, HttpContext c, IPrivacyService s, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var r = await s.ReadAsync(actor, session, id, ct); return r == null ? Results.Problem(statusCode: 404) : Results.Ok(r);
    }
    private static async Task<IResult> List(HttpContext c, IPrivacyService s, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!c.Request.IsHttps) return Results.Problem(statusCode: 403);
        var r = await s.ListAsync(actor, session, ct); return r == null ? Results.Problem(statusCode: 403) : Results.Ok(r);
    }
    private static async Task<IResult> Decide(Guid id, DecisionInput input, HttpContext c, IPrivacyService s, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (input.Revision is null || input.Approve is null || !await Mutation(c, a)) return Results.Problem(statusCode: 400);
        return Response(await s.DecideAsync(actor, session, id, input.Revision.Value, input.Approve.Value, input.Reason, ct), 200);
    }
    private static async Task<IResult> Issue(Guid id, HttpContext c, IPrivacyService s, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (!await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var token = await s.IssueCvTicketAsync(actor, session, id, ct); return token == null ? Results.Problem(statusCode: 404) : Results.Ok(new CvTicket(token, 120));
    }
    private static async Task<IResult> Redeem(TicketInput input, HttpContext c, IPrivacyService s, IAntiforgery a, CancellationToken ct)
    {
        var (actor, session) = Identity(c); if (string.IsNullOrWhiteSpace(input.Ticket) || !await Mutation(c, a)) return Results.Problem(statusCode: 400);
        var file = await s.RedeemCvTicketAsync(actor, session, input.Ticket, ct);
        c.Response.Headers["X-Content-Type-Options"] = "nosniff"; c.Response.Headers["Content-Security-Policy"] = "sandbox";
        return file == null ? Results.Problem(statusCode: 404) : Results.File(file.Content, "application/pdf", fileDownloadName: file.Name);
    }
    private static IResult Response(PrivacyDecisionResult r, int code) => r.Outcome switch
    {
        "Saved" => Results.Json(r.Receipt, statusCode: code),
        "Replayed" => Results.Ok(r.Receipt),
        "Forbidden" => Results.Problem(statusCode: 403),
        "NotFound" => Results.Problem(statusCode: 404),
        "Conflict" => Results.Problem(statusCode: 409),
        _ => Results.Problem(statusCode: 400)
    };
}
