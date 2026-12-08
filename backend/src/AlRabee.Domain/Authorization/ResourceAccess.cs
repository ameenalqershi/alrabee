namespace AlRabee.Domain.Authorization;

/// <summary>Ownership evidence derived from authoritative storage, never a caller assertion.</summary>
public readonly record struct ResourceAccess(Guid? OwnerUserId = null, Guid? OrganizationId = null,
    bool VerifiedOrganizationMembership = false)
{
    public bool IsOwnedBy(Guid userId) => userId != Guid.Empty && OwnerUserId == userId;
    public bool IsOrganizationMember => OrganizationId is { } id && id != Guid.Empty && VerifiedOrganizationMembership;
}
