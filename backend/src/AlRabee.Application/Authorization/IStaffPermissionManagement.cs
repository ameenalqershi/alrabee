using AlRabee.Domain.Authorization;

namespace AlRabee.Application.Authorization;

public interface IStaffPermissionManagement
{
    Task<bool> ReplaceAsync(Guid actorId, Guid sessionId, Guid targetId, IReadOnlyCollection<StaffPermission> permissions, CancellationToken ct);
    Task<bool> DisableAsync(Guid actorId, Guid sessionId, Guid targetId, CancellationToken ct);
}
