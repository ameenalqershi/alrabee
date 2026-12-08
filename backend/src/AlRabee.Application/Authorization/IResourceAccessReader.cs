using AlRabee.Domain.Authorization;

namespace AlRabee.Application.Authorization;

/// <summary>Read ownership and membership from storage. Unknown resources return null; never trust request IDs as ownership.</summary>
public interface IResourceAccessReader
{
    Task<ResourceAccess?> ReadStaffingAsync(Guid actorId, Guid requestId, CancellationToken cancellationToken);
    Task<ResourceAccess?> ReadApplicationAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<ResourceAccess?> ReadDocumentAsync(Guid documentId, CancellationToken cancellationToken);
    Task<ResourceAccess?> ReadOrganizationAsync(Guid actorId, Guid organizationId, CancellationToken cancellationToken);
}
