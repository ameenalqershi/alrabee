using AlRabee.Application.Jobs;
using AlRabee.Domain.Jobs;

namespace AlRabee.Api.Endpoints;

internal static class PublicJobEndpoints
{
    public static IEndpointRouteBuilder MapPublicJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/jobs", Search).WithName("SearchPublicJobs").WithTags("PublicJobs")
            .AllowAnonymous().Produces<PublicJobPage>().ProducesProblem(400);
        return endpoints;
    }

    private static async Task<IResult> Search(string? q, string? city, string? employmentType,
        DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt, Guid? beforeId, int? limit, string? category, int? experienceYears,
        HttpContext context, IPublicJobSearch jobs, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var criteria = JobSearchCriteria.Create(q, city, employmentType, publishedSince, beforePublishedAt, beforeId, limit, category, experienceYears);
        if (criteria.IsFailure) return Results.Problem(statusCode: 400);
        return Results.Ok(await jobs.SearchAsync(criteria.Value, ct));
    }
}
