using System.Security.Claims;
using AlRabee.Application.Applications;
using AlRabee.Domain.Applications;
using Microsoft.AspNetCore.Antiforgery;

namespace AlRabee.Api.Endpoints;

internal static class ApplicationSubmissionEndpoints
{
    public sealed record SubmissionInput(Guid DocumentId, string? CoverLetter, string? ConsentVersion);
    public static IEndpointRouteBuilder MapApplicationSubmission(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
            endpoints.MapPost(web ? "/api/v1/web/candidate/jobs/{id:guid}/applications" : "/api/v1/candidate/jobs/{id:guid}/applications", Submit)
                .WithName(web ? "SubmitWebApplication" : "SubmitApplication").WithTags("Applications")
                .RequireAuthorization(web ? "CandidateWeb" : "CandidateBearer").Produces<SubmissionReceipt>(201)
                .Produces<SubmissionReceipt>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
                .ProducesProblem(404).ProducesProblem(409).ProducesProblem(503);
        return endpoints;
    }

    private static async Task<IResult> Submit(Guid id, SubmissionInput input, HttpContext context, IAntiforgery antiforgery,
        ICandidateApplications applications, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (id == Guid.Empty || !await SavedJobEndpoints.ValidMutation(context, antiforgery))
            return Results.Problem(statusCode: 400);
        var validated = ApplicationSubmission.Create(input.DocumentId, input.CoverLetter, input.ConsentVersion);
        if (validated.IsFailure) return Results.Problem(statusCode: 400);
        var owner = Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var session = Guid.Parse(context.User.FindFirstValue("session_id")!);
        var result = await applications.SubmitAsync(owner, session, id, validated.Value, ct);
        return result.Outcome switch
        {
            SubmissionOutcome.Created => Results.Json(result.Receipt, statusCode: 201),
            SubmissionOutcome.Replayed => Results.Ok(result.Receipt),
            SubmissionOutcome.Forbidden => Results.Problem(statusCode: 403),
            SubmissionOutcome.NotFound or SubmissionOutcome.InvalidDocument => Results.Problem(statusCode: 404),
            SubmissionOutcome.Conflict => Results.Problem(statusCode: 409),
            _ => Results.Problem(statusCode: 503)
        };
    }
}
