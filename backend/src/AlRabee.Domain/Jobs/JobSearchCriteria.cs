using System.Text;
using AlRabee.Domain.Common;

namespace AlRabee.Domain.Jobs;

/// <summary>Bounded public search with stable descending publication/identifier cursor.</summary>
public sealed record JobSearchCriteria
{
    private JobSearchCriteria(string? query, string[] cities, string[] employmentTypes,
        DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt, Guid? beforeId, int limit, string[] categories, int? experienceYears, string[] workModes)
    {
        Query = query; Cities = Array.AsReadOnly(cities); EmploymentTypes = Array.AsReadOnly(employmentTypes); PublishedSince = publishedSince;
        BeforePublishedAt = beforePublishedAt; BeforeId = beforeId; Limit = limit; Categories = Array.AsReadOnly(categories); ExperienceYears = experienceYears; WorkModes = Array.AsReadOnly(workModes);
    }
    public string? Query { get; }
    public IReadOnlyList<string> Cities { get; }
    public IReadOnlyList<string> EmploymentTypes { get; }
    public IReadOnlyList<string> WorkModes { get; }
    public string? City => Cities.Count == 1 ? Cities[0] : null;
    public string? EmploymentType => EmploymentTypes.Count == 1 ? EmploymentTypes[0] : null;
    public DateTimeOffset? PublishedSince { get; }
    public DateTimeOffset? BeforePublishedAt { get; }
    public Guid? BeforeId { get; }
    public int Limit { get; }
    public IReadOnlyList<string> Categories { get; }
    public string? Category => Categories.Count == 1 ? Categories[0] : null;
    public int? ExperienceYears { get; }

    // Existing single-value callers remain source compatible.
    public static Result<JobSearchCriteria> Create(string? query, string? city, string? employmentType,
        DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt, Guid? beforeId, int? limit,
        string? category = null, int? experienceYears = null, string? workMode = null) =>
        CreateCombined(query, One(city), One(employmentType), publishedSince, beforePublishedAt, beforeId, limit,
            One(category), experienceYears, One(workMode));

    public static Result<JobSearchCriteria> CreateCombined(string? query, IReadOnlyList<string?> cities,
        IReadOnlyList<string?> employmentTypes, DateTimeOffset? publishedSince, DateTimeOffset? beforePublishedAt,
        Guid? beforeId, int? limit, IReadOnlyList<string?> categories, int? experienceYears, IReadOnlyList<string?> workModes)
    {
        var size = limit ?? 20;
        if (!Valid(query, 100) || experienceYears is < 0 or > 50 || size is < 1 or > 50 ||
            beforePublishedAt.HasValue != beforeId.HasValue || beforeId == Guid.Empty ||
            !TryValues(cities, 120, true, _ => true, out var c) ||
            !TryValues(categories, 120, true, _ => true, out var field) ||
            !TryValues(employmentTypes, 24, false, x => x is "FullTime" or "PartTime" or "Contract" or "Internship" or "Temporary", out var employment) ||
            !TryValues(workModes, 24, false, WorkMode.IsKnown, out var modes))
            return Invalid();
        var q = query is null ? null : Normalize(query.Trim());
        if (q is not null && q.Length < 2) return Invalid();
        return Result<JobSearchCriteria>.Success(new(q, c, employment, publishedSince?.ToUniversalTime(),
            beforePublishedAt?.ToUniversalTime(), beforeId, size, field, experienceYears, modes));
    }

    private static string?[] One(string? value) => value is null ? [] : [value];
    private static bool TryValues(IReadOnlyList<string?> values, int max, bool normalize, Func<string, bool> valid, out string[] result)
    {
        result = [];
        // Bound raw count before deduplicating so repeated values cannot inflate work.
        if (values.Count > 10) return false;
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (value is null || !Valid(value, max)) return false;
            var item = normalize ? Normalize(value.Trim()) : value;
            if (item.Length == 0 || !valid(item)) return false;
            unique.Add(item);
        }
        result = unique.Order(StringComparer.Ordinal).ToArray();
        return true;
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
