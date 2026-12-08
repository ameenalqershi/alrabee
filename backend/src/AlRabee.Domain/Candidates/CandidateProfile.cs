using AlRabee.Domain.Common;

namespace AlRabee.Domain.Candidates;

public sealed record ExperienceEntry(string? Employer, string? Title, DateOnly Start, DateOnly? End, string? Description);
public sealed record EducationEntry(string? Institution, string? Qualification, DateOnly Start, DateOnly? End);
public sealed record CandidatePreferences(string? DesiredTitle, string? DesiredCity, string? EmploymentType, bool Remote, string? WorkMode = null);

/// <summary>Validated profile snapshot. Collections are copied; no persistence or HTTP dependencies.</summary>
public sealed class CandidateProfile
{
    public string? Headline { get; }
    public string? Summary { get; }
    public string? City { get; }
    public IReadOnlyList<ExperienceEntry> Experience { get; }
    public IReadOnlyList<EducationEntry> Education { get; }
    public IReadOnlyList<string> Skills { get; }
    public CandidatePreferences Preferences { get; }

    private CandidateProfile(string? headline, string? summary, string? city, ExperienceEntry[] experience,
        EducationEntry[] education, string[] skills, CandidatePreferences preferences)
    {
        Headline = headline; Summary = summary; City = city;
        Experience = Array.AsReadOnly(experience); Education = Array.AsReadOnly(education);
        Skills = Array.AsReadOnly(skills); Preferences = preferences;
    }

    public static Result<CandidateProfile> Create(string? headline, string? summary, string? city,
        IReadOnlyList<ExperienceEntry?>? experience, IReadOnlyList<EducationEntry?>? education,
        IReadOnlyList<string?>? skills, CandidatePreferences? preferences, DateOnly today)
    {
        if (!Valid(headline, 160) || !Valid(summary, 4000, multiline: true) || !Valid(city, 120) ||
            (experience?.Count ?? 0) > 30 || (education?.Count ?? 0) > 20 || (skills?.Count ?? 0) > 50)
            return Invalid();
        var work = new List<ExperienceEntry>();
        foreach (var x in experience ?? [])
        {
            if (x is null || !Required(x.Employer, 160) || !Required(x.Title, 160) ||
                !Valid(x.Description, 2000, multiline: true) || !Dates(x.Start, x.End, today)) return Invalid();
            work.Add(x with { Employer = Clean(x.Employer), Title = Clean(x.Title), Description = Clean(x.Description) });
        }
        var study = new List<EducationEntry>();
        foreach (var x in education ?? [])
        {
            if (x is null || !Required(x.Institution, 160) || !Required(x.Qualification, 160) || !Dates(x.Start, x.End, today))
                return Invalid();
            study.Add(x with { Institution = Clean(x.Institution), Qualification = Clean(x.Qualification) });
        }
        var abilities = new List<string>();
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var skill in skills ?? [])
        {
            if (!Required(skill, 80) || !unique.Add(skill!.Trim())) return Invalid();
            abilities.Add(skill.Trim());
        }
        var p = preferences ?? new CandidatePreferences(null, null, null, false);
        if (!AlRabee.Domain.Jobs.WorkMode.IsOptional(p.WorkMode) || !Valid(p.DesiredTitle, 160) || !Valid(p.DesiredCity, 120) ||
            p.EmploymentType is not (null or "FullTime" or "PartTime" or "Contract" or "Internship" or "Temporary"))
            return Invalid();
        return Result<CandidateProfile>.Success(new CandidateProfile(Clean(headline), Clean(summary), Clean(city),
            work.ToArray(), study.ToArray(), abilities.ToArray(), p with { DesiredTitle = Clean(p.DesiredTitle), DesiredCity = Clean(p.DesiredCity), Remote = p.WorkMode is null ? p.Remote : p.WorkMode == "Remote" }));
    }

    private static bool Dates(DateOnly start, DateOnly? end, DateOnly today) =>
        start >= new DateOnly(1900, 1, 1) && start <= today && (end is null || (end >= start && end <= today));
    private static bool Required(string? value, int max) => !string.IsNullOrWhiteSpace(value) && Valid(value, max);
    private static bool Valid(string? value, int max, bool multiline = false) => value is null ||
        (value.Length <= max && !value.Any(c => char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t')));
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static Result<CandidateProfile> Invalid() => Result<CandidateProfile>.Failure(new Error("profile.invalid", "Invalid candidate profile fields."));
}
