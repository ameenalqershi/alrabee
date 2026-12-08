using System.Text;
using AlRabee.Domain.Common;

namespace AlRabee.Domain.Jobs;

/// <summary>Bounded public search with stable descending publication/identifier cursor.</summary>
public sealed record JobSearchCriteria
{
    private JobSearchCriteria(string? query, string? city, string? employmentType,
        DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt, Guid? beforeId, int limit, string? category, int? experienceYears)
    {
        Query = query; City = city; EmploymentType = employmentType; PublishedSince = publishedSince;
        BeforePublishedAt = beforePublishedAt; BeforeId = beforeId; Limit = limit; Category = category; ExperienceYears = experienceYears;
    }
    public string? Query { get; }
    public string? City { get; }
    public string? EmploymentType { get; }
    public DateTimeOffset? PublishedSince { get; }
    public DateTimeOffset? BeforePublishedAt { get; }
    public Guid? BeforeId { get; }
    public int Limit { get; }
    public string? Category { get; }
    public int? ExperienceYears { get; }

    public static Result<JobSearchCriteria> Create(string? query, string? city, string? employmentType,
        DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt, Guid? beforeId, int? limit, string? category = null, int? experienceYears = null)
    {
        var size = limit ?? 20;
        if (!Valid(query, 100) || !Valid(city, 120) || !Valid(category, 120) || experienceYears is < 0 or > 50 || size is < 1 or > 50 ||
            (beforePublishedAt.HasValue != beforeId.HasValue) || beforeId == Guid.Empty ||
            (employmentType is not null and not ("FullTime" or "PartTime" or "Contract" or "Internship" or "Temporary")))
            return Invalid();
        var q = query is null ? null : Normalize(query.Trim());
        var c = city is null ? null : Normalize(city.Trim());
        var field = category is null ? null : Normalize(category.Trim());
        if ((q is not null && q.Length < 2) || c == string.Empty || field == string.Empty) return Invalid();
        return Result<JobSearchCriteria>.Success(new(q, c, employmentType,
            publishedSince?.ToUniversalTime(), beforePublishedAt?.ToUniversalTime(), beforeId, size, field, experienceYears));
    }

    // Keep in parity with the stored PostgreSQL search projection in JobRecordConfiguration.
    public static string Normalize(string input)
    {
        var result = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (c is >= '\u064b' and <= '\u065f' or '\u0670' or '\u0640') continue;
            result.Append(c switch { 'أ' or 'إ' or 'آ' or 'ٱ' => 'ا', 'ى' => 'ي', _ => char.ToLowerInvariant(c) });
        }
        return result.ToString();
    }
    private static bool Valid(string? text, int maximum) => text is null ||
        (!string.IsNullOrWhiteSpace(text) && text.Length <= maximum &&
         !text.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format));
    private static Result<JobSearchCriteria> Invalid() =>
        Result<JobSearchCriteria>.Failure(new Error("jobs.search.invalid", "Invalid public job search."));
}
