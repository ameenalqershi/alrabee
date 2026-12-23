using AlRabee.Domain.Organizations;

namespace AlRabee.Application.Organizations;

public sealed record OrganizationSnapshot(Guid Id, string Name, string Status, long Version, string? ContactEmail,
    string? ContactPhone, string? City, string? Website, DateTimeOffset CreatedAt, string? Sector = null, string? Summary = null,
    bool PublicListing = false);
public enum OrganizationOutcome { Saved, Forbidden, NotFound, Conflict, Invalid, Quota }
public sealed record OrganizationResult(OrganizationOutcome Outcome, OrganizationSnapshot? Organization = null);

public interface IOrganizations
{
    Task<IReadOnlyList<OrganizationSnapshot>?> ListOwnedAsync(Guid owner, CancellationToken ct);
    Task<OrganizationResult> CreateAsync(Guid owner, OrganizationDetails details, CancellationToken ct);
    Task<OrganizationResult> UpdateAsync(Guid owner, Guid id, long version, OrganizationDetails details, CancellationToken ct);
    Task<IReadOnlyList<OrganizationSnapshot>?> ListForReviewAsync(Guid actor, Guid session, Guid? after, CancellationToken ct);
    Task<OrganizationResult> ReviewAsync(Guid actor, Guid session, Guid id, long version, string status, string reason, CancellationToken ct);
}
