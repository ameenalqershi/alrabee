using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class AuthorizationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid candidateId,
        Guid employerId, Guid organizationId, Guid otherOrganizationId, Guid applicationId, Guid documentId)
    {
        await using var db = new AlRabeeDbContext(options);
        var gate = new RecruitmentAuthorizer(new EfResourceAccessReader(db));
        var candidate = new RecruitmentActor(candidateId, ActorKind.Candidate);
        var employer = new RecruitmentActor(employerId, ActorKind.Employer, true, Enum.GetValues<StaffPermission>());
        var admin = new RecruitmentActor(Guid.NewGuid(), ActorKind.PlatformStaff, true,
            [StaffPermission.ReviewStaffing, StaffPermission.ManageApplications, StaffPermission.ReadCandidateDocuments]);
        var unknown = new RecruitmentActor(Guid.NewGuid(), ActorKind.Employer);

        Assert.True(await gate.CanSubmitStaffingAsync(employer, organizationId));
        Assert.False(await gate.CanSubmitStaffingAsync(employer, otherOrganizationId));
        Assert.False(await gate.CanSubmitStaffingAsync(unknown, organizationId));
        Assert.False(await gate.CanSubmitStaffingAsync(candidate, organizationId));
        Assert.False(await gate.CanSubmitStaffingAsync(employer, Guid.NewGuid()));

        var request = await db.StaffingRequests.AsNoTracking().Where(x => x.OrganizationId == organizationId).FirstAsync();
        Assert.True(await gate.CanAccessStaffingAsync(employer, request.Id, RecruitmentOperation.ReadStaffing));
        Assert.True(await gate.CanAccessStaffingAsync(employer, request.Id, RecruitmentOperation.ClarifyStaffing));
        Assert.False(await gate.CanAccessStaffingAsync(employer, request.Id, RecruitmentOperation.ReviewStaffing));
        Assert.False(await gate.CanAccessStaffingAsync(employer, request.Id, RecruitmentOperation.PublishJob));
        Assert.False(await gate.CanAccessStaffingAsync(unknown, request.Id, RecruitmentOperation.ReadStaffing));
        Assert.True(await gate.CanAccessStaffingAsync(admin, request.Id, RecruitmentOperation.ReviewStaffing));
        Assert.False(await gate.CanAccessStaffingAsync(admin, Guid.NewGuid(), RecruitmentOperation.ReviewStaffing));

        Assert.True(await gate.CanAccessApplicationAsync(candidate, applicationId, RecruitmentOperation.ReadOwnApplication));
        Assert.True(await gate.CanAccessApplicationAsync(candidate, applicationId, RecruitmentOperation.WithdrawApplication));
        Assert.False(await gate.CanAccessApplicationAsync(employer, applicationId, RecruitmentOperation.ReadOwnApplication));
        Assert.False(await gate.CanAccessApplicationAsync(employer, applicationId, RecruitmentOperation.ManageApplications));
        Assert.True(await gate.CanAccessApplicationAsync(admin, applicationId, RecruitmentOperation.ManageApplications));
        Assert.False(await gate.CanAccessApplicationAsync(admin, Guid.NewGuid(), RecruitmentOperation.ManageApplications));
        Assert.False(await gate.CanAccessApplicationAsync(candidate, applicationId, RecruitmentOperation.Apply));

        Assert.True(await gate.CanAccessDocumentAsync(candidate, documentId, RecruitmentOperation.ManageOwnDocument));
        Assert.False(await gate.CanAccessDocumentAsync(employer, documentId, RecruitmentOperation.ReadCandidateDocument));
        Assert.True(await gate.CanAccessDocumentAsync(admin, documentId, RecruitmentOperation.ReadCandidateDocument));
        Assert.False(await gate.CanAccessDocumentAsync(admin, Guid.NewGuid(), RecruitmentOperation.ReadCandidateDocument));
        Assert.False(await gate.CanAccessDocumentAsync(candidate, documentId, RecruitmentOperation.PublishJob));

        // Organization suspension invalidates the employer's membership evidence without affecting staff review.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Organizations.Where(x => x.Id == organizationId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Suspended"));
        Assert.False(await gate.CanSubmitStaffingAsync(employer, organizationId));
        Assert.False(await gate.CanAccessStaffingAsync(employer, request.Id, RecruitmentOperation.ReadStaffing));
        Assert.True(await gate.CanAccessStaffingAsync(admin, request.Id, RecruitmentOperation.ReviewStaffing));
        await tx.RollbackAsync();
    }
}
