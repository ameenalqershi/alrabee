using System.Security.Claims;
using AlRabee.Api.Authentication;
using AlRabee.Api.Configuration;
using AlRabee.Application.Candidates;
using AlRabee.Application.Identity;
using AlRabee.Domain.Candidates;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;

namespace AlRabee.Api.Endpoints;

internal static class CandidateProfileEndpoints
{
    public sealed record UpdateProfileRequest(long Version, string? Headline, string? Summary, string? City,
        ExperienceEntry?[]? Experience, EducationEntry?[]? Education, string?[]? Skills, CandidatePreferences? Preferences, string? DisplayName = null);
    public sealed record ProfileResponse(long Version, string? Headline, string? Summary, string? City,
        IReadOnlyList<ExperienceEntry> Experience, IReadOnlyList<EducationEntry> Education,
        IReadOnlyList<string> Skills, CandidatePreferences Preferences, string DisplayName)
    {
        public static ProfileResponse From(CandidateProfileSnapshot snapshot) => new(snapshot.Version, snapshot.Profile.Headline,
            snapshot.Profile.Summary, snapshot.Profile.City, snapshot.Profile.Experience, snapshot.Profile.Education, snapshot.Profile.Skills, snapshot.Profile.Preferences, snapshot.DisplayName);
    }

    public static IEndpointRouteBuilder MapCandidateProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var mobile = endpoints.MapGroup("/api/v1/candidate/profile").WithTags("CandidateProfile")
            .RequireAuthorization("CandidateBearer");
        mobile.MapGet("", Read).WithName("ReadCandidateProfile").Produces<ProfileResponse>().ProducesProblem(401).ProducesProblem(403);
        mobile.MapPut("", Update).WithName("UpdateCandidateProfile").Produces<ProfileResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);

        var web = endpoints.MapGroup("/api/v1/web/candidate/profile").WithTags("CandidateProfile")
            .RequireAuthorization("CandidateWeb");
        web.MapGet("", Read).WithName("ReadWebCandidateProfile").Produces<ProfileResponse>().ProducesProblem(401).ProducesProblem(403);
        web.MapPut("", UpdateWeb).WithName("UpdateWebCandidateProfile").Produces<ProfileResponse>().ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(409);
        return endpoints;
    }

    private static Guid Owner(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Guid.Parse(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    private static async Task<IResult> Read(HttpContext context, ICandidateProfiles profiles, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var profile = await profiles.ReadAsync(owner, ct);
        return profile is null ? Results.Problem(statusCode: 403) : Results.Ok(ProfileResponse.From(profile));
    }

    private static async Task<IResult> Update(UpdateProfileRequest request, HttpContext context, ICandidateProfiles profiles, TimeProvider clock, CancellationToken ct)
    {
        var owner = Owner(context);
        if (!context.Request.IsHttps) return Results.Problem(statusCode: 403);
        var validated = CandidateProfile.Create(request.Headline, request.Summary, request.City, request.Experience,
            request.Education, request.Skills, request.Preferences, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        if (validated.IsFailure || request.Version < 0 || request.Version == long.MaxValue ||
            (request.DisplayName is not null && !RegistrationRules.ValidDisplayName(request.DisplayName)))
            return Results.Problem(statusCode: 400, title: "Invalid candidate profile.");
        var outcome = await profiles.SaveAsync(owner, request.Version, validated.Value, ct, request.DisplayName);
        var saved = outcome == ProfileWriteOutcome.Saved ? await profiles.ReadAsync(owner, ct) : null;
        return outcome switch
        {
            ProfileWriteOutcome.Saved when saved is not null => Results.Ok(ProfileResponse.From(saved)),
            ProfileWriteOutcome.Conflict => Results.Problem(statusCode: 409, title: "Profile version changed. Reload before saving."),
            _ => Results.Problem(statusCode: 403)
        };
    }

    private static async Task<IResult> UpdateWeb(UpdateProfileRequest request, HttpContext context, ICandidateProfiles profiles,
        TimeProvider clock, IAntiforgery antiforgery, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var options = context.RequestServices.GetRequiredService<IOptions<WebSessionOptions>>().Value;
        if (!context.Request.IsHttps || !options.Enabled || context.Request.Headers.Origin.Count != 1 ||
            !string.Equals(context.Request.Headers.Origin.ToString(), options.Origin, StringComparison.Ordinal) ||
            context.Request.Headers["X-CSRF-TOKEN"].Count != 1) return Results.Problem(statusCode: 400);
        try { await antiforgery.ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException) { return Results.Problem(statusCode: 400); }
        return await Update(request, context, profiles, clock, ct);
    }
}
