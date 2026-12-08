namespace AlRabee.Domain.Authorization;

/// <summary>Central deny-by-default policy. Business state invariants are additionally checked by each use case.</summary>
public static class RecruitmentAccessPolicy
{
    public static bool Allows(RecruitmentActor actor, RecruitmentOperation operation, ResourceAccess resource = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (actor.UserId == Guid.Empty) return false;
        return actor.Kind switch
        {
            ActorKind.Candidate => operation switch
            {
                RecruitmentOperation.Apply => true,
                RecruitmentOperation.ReadOwnApplication or RecruitmentOperation.WithdrawApplication
                    or RecruitmentOperation.ManageOwnDocument => resource.IsOwnedBy(actor.UserId),
                _ => false
            },
            ActorKind.Employer => operation switch
            {
                RecruitmentOperation.SubmitStaffing or RecruitmentOperation.ReadStaffing
                    or RecruitmentOperation.ClarifyStaffing or RecruitmentOperation.RequestStaffingCancellation
                    => resource.IsOrganizationMember,
                _ => false
            },
            ActorKind.PlatformStaff => StaffGrant(operation) is { } permission && actor.HasPermission(permission),
            _ => false
        };
    }

    private static StaffPermission? StaffGrant(RecruitmentOperation operation) => operation switch
    {
        RecruitmentOperation.ReadStaffing or RecruitmentOperation.ReviewStaffing => StaffPermission.ReviewStaffing,
        RecruitmentOperation.PrepareJob => StaffPermission.PrepareJob,
        RecruitmentOperation.PublishJob => StaffPermission.PublishJob,
        RecruitmentOperation.EditJob => StaffPermission.EditJob,
        RecruitmentOperation.CloseJob => StaffPermission.CloseJob,
        RecruitmentOperation.ManageApplications => StaffPermission.ManageApplications,
        RecruitmentOperation.ReadCandidateDocument => StaffPermission.ReadCandidateDocuments,
        RecruitmentOperation.CoordinateInterviews => StaffPermission.CoordinateInterviews,
        RecruitmentOperation.ReviewOrganizations => StaffPermission.ReviewOrganizations,
        RecruitmentOperation.ManageUsers => StaffPermission.ManageUsers,
        RecruitmentOperation.ReviewReports => StaffPermission.ReviewReports,
        RecruitmentOperation.ReadAudit => StaffPermission.ReadAudit,
        RecruitmentOperation.ManageStaff => StaffPermission.ManageStaff,
        RecruitmentOperation.ManagePrivacy => StaffPermission.ManagePrivacy,
        _ => null
    };
}
