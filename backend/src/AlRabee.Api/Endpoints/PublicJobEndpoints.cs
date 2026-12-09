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

    private static async Task<IResult> Search(string? q, string[]? city, string[]? employmentType,
        string? publishedSince, string? beforePublishedAt, string? beforeId, string? limit, string[]? category, string? experienceYears,
        string[]? workMode, HttpContext context, IPublicJobSearch jobs, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        foreach (var key in new[] { "q", "publishedSince", "beforePublishedAt", "beforeId", "limit", "experienceYears" })
            if (context.Request.Query[key].Count > 1) return Results.Problem(statusCode: 400);
        if (!Date(publishedSince, out var since) || !Date(beforePublishedAt, out var before) ||
            !Integer(limit, out var size) || !Integer(experienceYears, out var years))
            return Results.Problem(statusCode: 400);
        Guid? id = null;
        if (beforeId is not null)
        {
            if (!Guid.TryParseExact(beforeId, "D", out var parsed)) return Results.Problem(statusCode: 400);
            id = parsed;
        }
        var criteria = JobSearchCriteria.CreateCombined(q, city ?? [], employmentType ?? [], since, before, id, size, category ?? [], years, workMode ?? []);
        if (criteria.IsFailure) return Results.Problem(statusCode: 400);
        return Results.Ok(await jobs.SearchAsync(criteria.Value, ct));
    }
    private static bool Integer(string? value, out int? result)
    {
        result = null; if (value is null) return true;
        if (!int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var parsed)) return false;
        result = parsed; return true;
    }
    private static bool Date(string? value, out DateTimeOffset? result)
    {
        result = null; if (value is null) return true;
        if (value.Length > 64 || !DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed)) return false;
        result = parsed; return true;
    }
}
