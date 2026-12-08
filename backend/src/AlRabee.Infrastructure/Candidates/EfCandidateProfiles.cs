using System.Text.Json;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Candidates;

public sealed class EfCandidateProfiles(AlRabeeDbContext db, TimeProvider clock) : ICandidateProfiles
{
    private sealed record Details(ExperienceEntry[]? Experience, EducationEntry[]? Education, string[]? Skills, CandidatePreferences? Preferences);

    private Task<bool> IsCandidate(Guid id, CancellationToken ct) =>
        (from a in db.PublicAccounts.AsNoTracking()
         join u in db.Users.AsNoTracking() on a.UserId equals u.Id
         where a.UserId == id && a.Kind == "Candidate" && !a.Suspended && u.EmailConfirmed
         select a).AnyAsync(ct);

    public async Task<CandidateProfileSnapshot?> ReadAsync(Guid userId, CancellationToken ct)
    {
        if (!await IsCandidate(userId, ct)) return null;
        var record = await db.Profiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct);
        var details = record is null ? null : JsonSerializer.Deserialize<Details>(record.DetailsJson);
        var result = CandidateProfile.Create(record?.Headline, record?.Summary, record?.City,
            details?.Experience, details?.Education, details?.Skills, details?.Preferences,
            DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        if (result.IsFailure) throw new InvalidOperationException("Stored candidate profile failed validation.");
        return new CandidateProfileSnapshot(record?.Version ?? 0, result.Value);
    }

    public async Task<ProfileWriteOutcome> SaveAsync(Guid userId, long expectedVersion, CandidateProfile profile, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (expectedVersion < 0 || expectedVersion == long.MaxValue) return ProfileWriteOutcome.Conflict;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize concurrent creation and updates for this candidate.
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {userId} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        if (!await IsCandidate(userId, ct)) return ProfileWriteOutcome.Forbidden;
        var record = await db.Profiles.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if ((record?.Version ?? 0) != expectedVersion) return ProfileWriteOutcome.Conflict;
        if (record is null)
        {
            record = new ProfileRecord { UserId = userId, CreatedAt = clock.GetUtcNow() };
            db.Profiles.Add(record);
        }
        record.Headline = profile.Headline;
        record.Summary = profile.Summary;
        record.City = profile.City;
        record.Version = expectedVersion + 1;
        record.DetailsJson = JsonSerializer.Serialize(new Details(profile.Experience.ToArray(), profile.Education.ToArray(), profile.Skills.ToArray(), profile.Preferences));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return ProfileWriteOutcome.Conflict; }
        await tx.CommitAsync(ct);
        return ProfileWriteOutcome.Saved;
    }
}
