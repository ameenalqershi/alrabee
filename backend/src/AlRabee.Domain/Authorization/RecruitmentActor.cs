namespace AlRabee.Domain.Authorization;

/// <summary>Server-derived identity and grants. Never construct from a public request DTO.</summary>
public sealed class RecruitmentActor
{
    private readonly HashSet<StaffPermission> _permissions;
    public Guid UserId { get; }
    public ActorKind Kind { get; }
    public bool HasVerifiedStaffMfa { get; }

    public RecruitmentActor(Guid userId, ActorKind kind, bool hasVerifiedStaffMfa = false,
        IEnumerable<StaffPermission>? permissions = null)
    {
        UserId = userId;
        Kind = kind;
        HasVerifiedStaffMfa = kind == ActorKind.PlatformStaff && hasVerifiedStaffMfa;
        _permissions = kind == ActorKind.PlatformStaff
            ? new HashSet<StaffPermission>(permissions ?? [])
            : [];
    }

    public bool HasPermission(StaffPermission permission) =>
        Kind == ActorKind.PlatformStaff && HasVerifiedStaffMfa && _permissions.Contains(permission);
}
