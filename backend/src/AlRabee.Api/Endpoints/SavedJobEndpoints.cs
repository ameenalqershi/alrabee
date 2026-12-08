using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Application.Jobs;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class SavedJobEndpoints
{
    public static IEndpointRouteBuilder MapSavedJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        foreach (var web in new[] { false, true })
        {
            var suffix = web ? "Web" : "";
            var group = endpoints.MapGroup(web ? "/api/v1/web/candidate/saved-jobs" : "/api/v1/candidate/saved-jobs")
                .WithTags("SavedJobs").RequireAuthorization(web ? "CandidateWeb" : "CandidateBearer");
            group.MapGet("", List).WithName("List" + suffix + "SavedJobs").Produces<SavedJobPage>()
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
            group.MapPut("/{id:guid}", Save).WithName("Save" + suffix + "Job").Produces(204)
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
            group.MapDelete("/{id:guid}", Remove).WithName("Remove" + suffix + "SavedJob").Produces(204)
                .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403);
        }
        return endpoints;
    }

    private static Guid Owner(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    internal static async Task<bool> ValidMutation(HttpContext context, IAntiforgery antiforgery)
    {
        if (!context.Request.IsHttps) return false;
        if (context.User.Identity?.AuthenticationType != PublicSessionAuthentication.WebScheme) return true;
        var options = context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value;
        if (!options.Enabled || context.Request.Headers.Origin.Count != 1 ||
            !string.Equals(context.Request.Headers.Origin.ToString(), options.Origin, StringComparison.Ordinal) ||
            context.Request.Headers["X-CSRF-TOKEN"].Count != 1) return false;
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static async Task<IResult> List(DateTimeOffset? beforeSavedAt, Guid? beforeJobId, int? limit,
        HttpContext context, ISavedJobs saved, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var size = limit ?? 20;
        if (size is < 1 or > 50 || beforeSavedAt.HasValue != beforeJobId.HasValue || beforeJobId == Guid.Empty)
            return Results.Problem(statusCode: 400);
        var page = await saved.ListAsync(owner, beforeSavedAt?.ToUniversalTime(), beforeJobId, size, ct);
        return page is null ? Results.Problem(statusCode: 403) : Results.Ok(page);
    }

    private static async Task<IResult> Save(Guid id, HttpContext context, ISavedJobs saved, IAntiforgery antiforgery, CancellationToken ct)
    {
        var owner = Owner(context);
        if (id == Guid.Empty || !await ValidMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        return Response(await saved.SaveAsync(owner, id, ct));
    }

    private static async Task<IResult> Remove(Guid id, HttpContext context, ISavedJobs saved, IAntiforgery antiforgery, CancellationToken ct)
    {
        var owner = Owner(context);
        if (id == Guid.Empty || !await ValidMutation(context, antiforgery)) return Results.Problem(statusCode: 400);
        return Response(await saved.RemoveAsync(owner, id, ct));
    }

    private static IResult Response(SavedJobOutcome outcome) => outcome switch
    {
        SavedJobOutcome.Success => Results.NoContent(),
        SavedJobOutcome.NotFound => Results.Problem(statusCode: 404),
        _ => Results.Problem(statusCode: 403)
    };
}
