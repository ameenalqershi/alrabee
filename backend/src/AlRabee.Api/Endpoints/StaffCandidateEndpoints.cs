using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Authorization;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class StaffCandidateEndpoints
{
    public sealed record EvaluationInput(Guid EvaluationId, long? Revision, string? Note);
    public static IEndpointRouteBuilder MapStaffCandidateEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/staff/web/jobs/{job:guid}/candidates" : "/api/v1/staff/jobs/{job:guid}/candidates")
                .WithTags("StaffCandidates").RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ManageApplications, web));
            group.MapGet("", List).WithName("List" + suffix + "StaffCandidates").Produces<StaffCandidatePage>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            group.MapGet("/{application:guid}", Read).WithName("Read" + suffix + "StaffCandidate").Produces<StaffCandidateDetail>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapGet("/{application:guid}/cv", Download).WithName("Download" + suffix + "ApplicationCv")
                .RequireAuthorization(StaffAuthenticationHandler.PermissionPolicy(StaffPermission.ReadCandidateDocuments, web))
                .Produces(200, contentType: "application/pdf").ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapGet("/{application:guid}/evaluations", Evaluations).WithName("List" + suffix + "StaffEvaluations").Produces<StaffEvaluation[]>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapPost("/{application:guid}/evaluations", Evaluate).WithName("Save" + suffix + "StaffEvaluation").Produces<StaffEvaluation>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        }
        return endpoints;
    }

    private static (Guid Actor, Guid Session) Identity(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return (Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!), Guid.Parse(context.User.FindFirstValue("session_id")!));
    }
    private static async Task<IResult> List(Guid job, string? status, DateTimeOffset? before, Guid? beforeId, int? limit, HttpContext context, IStaffCandidates service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        var size = limit ?? 20;
        if (job == Guid.Empty || !StaffEvaluationPolicy.ValidStatus(status) || size is < 1 or > 50 || before.HasValue != beforeId.HasValue || beforeId == Guid.Empty)
            return Results.Problem(statusCode: 400);
        var page = await service.ListAsync(actor, session, job, status, before?.ToUniversalTime(), beforeId, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }
    private static async Task<IResult> Read(Guid job, Guid application, HttpContext context, IStaffCandidates service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        var candidate = await service.ReadAsync(actor, session, job, application, ct);
        return candidate is null ? Results.Problem(statusCode: 404) : Results.Ok(candidate);
    }
    private static async Task<IResult> Download(Guid job, Guid application, HttpContext context, IStaffCandidates service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] = "sandbox";
        var file = await service.DownloadAsync(actor, session, job, application, ct);
        return file is null ? Results.Problem(statusCode: 404) :
            Results.File(file.Content, "application/pdf", fileDownloadName: file.Name, enableRangeProcessing: false);
    }
    private static async Task<IResult> Evaluations(Guid job, Guid application, HttpContext context, IStaffCandidates service, CancellationToken ct)
    {
        var (actor, session) = Identity(context);
        var rows = await service.EvaluationsAsync(actor, session, job, application, ct);
        return rows is null ? Results.Problem(statusCode: 404) : Results.Ok(rows);
    }
    private static async Task<IResult> Evaluate(Guid job, Guid application, EvaluationInput input, HttpContext context, IAntiforgery antiforgery, IStaffCandidates service, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var valid = context.User.Identity?.AuthenticationType == StaffAuthenticationHandler.WebScheme
            ? await StaffWebBoundary.ValidateMutation(context, antiforgery) : context.Request.IsHttps;
        if (!valid) return Results.Problem(statusCode: 400);
        if (context.User.Identity?.IsAuthenticated != true) return Results.Problem(statusCode: 401);
        var (actor, session) = Identity(context);
        if (job == Guid.Empty || application == Guid.Empty || input.EvaluationId == Guid.Empty || input.Revision is null or < 0 || !StaffEvaluationPolicy.ValidNote(input.Note))
            return Results.Problem(statusCode: 400);
        var result = await service.EvaluateAsync(actor, session, job, application, input.EvaluationId, input.Revision.Value, input.Note, ct);
        return result.Outcome switch
        {
            EvaluationOutcome.Saved => Results.Ok(result.Evaluation),
            EvaluationOutcome.Forbidden => Results.Problem(statusCode: 403),
            EvaluationOutcome.NotFound => Results.Problem(statusCode: 404),
            EvaluationOutcome.Conflict => Results.Problem(statusCode: 409),
            _ => Results.Problem(statusCode: 400)
        };
    }
}
