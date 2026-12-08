using System.Text.Json.Serialization;
using AlRabee.Application.Jobs;

namespace AlRabee.Api.Contracts.V1;

public sealed record PublicJobDetailResponse(Guid Id, string Title, string Description, string City, string EmploymentType,
    DateTimeOffset PublishedAt, DateTimeOffset? ExpiresAt, string? Category, int? MinimumExperienceYears,
    string CanonicalPath, PublicJobPosting StructuredData)
{
    public static PublicJobDetailResponse From(PublicJobDetail job)
    {
        // Relative, deterministic path; never build canonical URLs from untrusted request Host headers.
        var path = $"/jobs/{job.Id:D}";
        return new(job.Id, job.Title, job.Description, job.City, job.EmploymentType, job.PublishedAt,
            job.ExpiresAt, job.Category, job.MinimumExperienceYears, path,
            new PublicJobPosting(job.Title, System.Net.WebUtility.HtmlEncode(job.Description), job.PublishedAt, job.ExpiresAt,
                job.EmploymentType switch
                {
                    "FullTime" => "FULL_TIME", "PartTime" => "PART_TIME", "Contract" => "CONTRACTOR",
                    "Internship" => "INTERN", "Temporary" => "TEMPORARY", _ => null
                }, new PublicHiringOrganization("Confidential"), new PublicJobLocation(new PublicJobAddress(job.City))));
    }
}

public sealed record PublicJobPosting(string Title, string Description, DateTimeOffset DatePosted,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? ValidThrough,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? EmploymentType,
    PublicHiringOrganization HiringOrganization, PublicJobLocation JobLocation)
{
    [JsonPropertyName("@context")] public string Context => "https://schema.org";
    [JsonPropertyName("@type")] public string Type => "JobPosting";
}
public sealed record PublicHiringOrganization(string Name)
{
    [JsonPropertyName("@type")] public string Type => "Organization";
}
public sealed record PublicJobLocation(PublicJobAddress Address)
{
    [JsonPropertyName("@type")] public string Type => "Place";
}
public sealed record PublicJobAddress(string AddressLocality)
{
    [JsonPropertyName("@type")] public string Type => "PostalAddress";
}
