using System.Text.Encodings.Web;
using System.Text.Json;
using AlRabee.Application.Jobs;
using AlRabee.Api.Contracts.V1;
using AlRabee.Domain.Jobs;

namespace AlRabee.Api.Endpoints;

internal static class PublicJobEndpoints
{
    // The web frontend may embed JobPosting JSON. Explicitly escape HTML-sensitive characters
    // instead of inheriting ASP.NET's relaxed JSON encoder.
    private static readonly JsonSerializerOptions DetailJson = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Default
    };
    public static IEndpointRouteBuilder MapPublicJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/jobs", Search).WithName("SearchPublicJobs").WithTags("PublicJobs")
            .AllowAnonymous().Produces<PublicJobPage>().ProducesProblem(400);
        endpoints.MapGet("/api/v1/jobs/{id:guid}", Detail).WithName("ReadPublicJob").WithTags("PublicJobs")
            .AllowAnonymous().Produces<PublicJobDetailResponse>().ProducesProblem(404);
        return endpoints;
    }

    private static async Task<IResult> Detail(Guid id, HttpContext context, IPublicJobDetail jobs, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var job = id == Guid.Empty ? null : await jobs.ReadAsync(id, ct);
        return job is null ? Results.Problem(statusCode: 404) : Results.Json(PublicJobDetailResponse.From(job), DetailJson);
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
