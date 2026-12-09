using AlRabee.Domain.Candidates;

namespace AlRabee.Application.Candidates;

public sealed record CandidateProfileSnapshot(long Version, CandidateProfile Profile, string DisplayName = "");
public enum ProfileWriteOutcome { Saved, Conflict, Forbidden }
public interface ICandidateProfiles
{
    Task<CandidateProfileSnapshot?> ReadAsync(Guid userId, CancellationToken ct);
    Task<ProfileWriteOutcome> SaveAsync(Guid userId, long expectedVersion, CandidateProfile profile, CancellationToken ct, string? displayName = null);
}
