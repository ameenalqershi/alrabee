using AlRabee.Domain.Authorization;

namespace AlRabee.UnitTests.Authorization;

public sealed class RecruitmentAccessPolicyTests
{
    private static readonly Guid User = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Other = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly ResourceAccess Owned = new(User, Other, true);
    private static readonly RecruitmentOperation[] EmployerOperations =
    [
        RecruitmentOperation.SubmitStaffing, RecruitmentOperation.ReadStaffing,
        RecruitmentOperation.ClarifyStaffing, RecruitmentOperation.RequestStaffingCancellation
    ];
    private static readonly RecruitmentOperation[] CandidateOperations =
    [
        RecruitmentOperation.Apply, RecruitmentOperation.ReadOwnApplication,
        RecruitmentOperation.WithdrawApplication, RecruitmentOperation.ManageOwnDocument
    ];

    [Fact]
    public void Employer_even_with_forged_admin_grants_cannot_manage_jobs_or_candidates()
    {
        var actor = new RecruitmentActor(User, ActorKind.Employer, true, Enum.GetValues<StaffPermission>());
        foreach (var operation in Enum.GetValues<RecruitmentOperation>())
            Assert.Equal(EmployerOperations.Contains(operation), RecruitmentAccessPolicy.Allows(actor, operation, Owned));
        foreach (var operation in EmployerOperations)
        {
            Assert.False(RecruitmentAccessPolicy.Allows(actor, operation, new ResourceAccess(User, Other, false)));
            Assert.False(RecruitmentAccessPolicy.Allows(actor, operation, new ResourceAccess(User, Guid.Empty, true)));
        }
    }

    [Fact]
    public void Candidate_is_restricted_to_own_records()
    {
        var actor = new RecruitmentActor(User, ActorKind.Candidate, true, Enum.GetValues<StaffPermission>());
        foreach (var operation in Enum.GetValues<RecruitmentOperation>())
            Assert.Equal(CandidateOperations.Contains(operation), RecruitmentAccessPolicy.Allows(actor, operation, Owned));
        foreach (var operation in CandidateOperations.Where(x => x != RecruitmentOperation.Apply))
            Assert.False(RecruitmentAccessPolicy.Allows(actor, operation, new ResourceAccess(Other, Other, true)));
    }

    [Fact]
    public void Staff_without_mfa_or_grants_is_denied_for_every_operation()
    {
        var noMfa = new RecruitmentActor(User, ActorKind.PlatformStaff, false, Enum.GetValues<StaffPermission>());
        var noGrant = new RecruitmentActor(User, ActorKind.PlatformStaff, true);
        foreach (var operation in Enum.GetValues<RecruitmentOperation>())
        {
            Assert.False(RecruitmentAccessPolicy.Allows(noMfa, operation, Owned));
            Assert.False(RecruitmentAccessPolicy.Allows(noGrant, operation, Owned));
        }
    }

    [Theory]
    [InlineData(StaffPermission.ReviewStaffing, RecruitmentOperation.ReadStaffing)]
    [InlineData(StaffPermission.ReviewStaffing, RecruitmentOperation.ReviewStaffing)]
    [InlineData(StaffPermission.PrepareJob, RecruitmentOperation.PrepareJob)]
    [InlineData(StaffPermission.PublishJob, RecruitmentOperation.PublishJob)]
    [InlineData(StaffPermission.EditJob, RecruitmentOperation.EditJob)]
    [InlineData(StaffPermission.CloseJob, RecruitmentOperation.CloseJob)]
    [InlineData(StaffPermission.ManageApplications, RecruitmentOperation.ManageApplications)]
    [InlineData(StaffPermission.ReadCandidateDocuments, RecruitmentOperation.ReadCandidateDocument)]
    [InlineData(StaffPermission.CoordinateInterviews, RecruitmentOperation.CoordinateInterviews)]
    [InlineData(StaffPermission.ReviewOrganizations, RecruitmentOperation.ReviewOrganizations)]
    [InlineData(StaffPermission.ManageUsers, RecruitmentOperation.ManageUsers)]
    [InlineData(StaffPermission.ReviewReports, RecruitmentOperation.ReviewReports)]
    [InlineData(StaffPermission.ReadAudit, RecruitmentOperation.ReadAudit)]
    [InlineData(StaffPermission.ManageStaff, RecruitmentOperation.ManageStaff)]
    [InlineData(StaffPermission.ManagePrivacy, RecruitmentOperation.ManagePrivacy)]
    public void Staff_permissions_are_explicit_and_do_not_imply_other_grants(StaffPermission permission, RecruitmentOperation operation)
    {
        var actor = new RecruitmentActor(User, ActorKind.PlatformStaff, true, [permission]);
        Assert.True(RecruitmentAccessPolicy.Allows(actor, operation, Owned));
        foreach (var other in Enum.GetValues<RecruitmentOperation>().Where(x => x != operation))
        {
            var sameReviewGrant = permission == StaffPermission.ReviewStaffing &&
                other is RecruitmentOperation.ReadStaffing or RecruitmentOperation.ReviewStaffing;
            Assert.Equal(sameReviewGrant, RecruitmentAccessPolicy.Allows(actor, other, Owned));
        }
    }

    [Fact]
    public void Anonymous_unknown_and_empty_id_are_denied()
    {
        foreach (var kind in new[] { ActorKind.Anonymous, (ActorKind)99 })
            Assert.False(RecruitmentAccessPolicy.Allows(new RecruitmentActor(User, kind), RecruitmentOperation.Apply, Owned));
        Assert.False(RecruitmentAccessPolicy.Allows(new RecruitmentActor(Guid.Empty, ActorKind.PlatformStaff, true, [StaffPermission.PublishJob]), RecruitmentOperation.PublishJob));
        Assert.False(RecruitmentAccessPolicy.Allows(new RecruitmentActor(User, ActorKind.PlatformStaff, true, [(StaffPermission)999]), (RecruitmentOperation)999));
    }
}
