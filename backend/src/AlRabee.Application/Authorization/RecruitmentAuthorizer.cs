using AlRabee.Domain.Authorization;

namespace AlRabee.Application.Authorization;

public sealed class RecruitmentAuthorizer(IResourceAccessReader resources)
{
    public async Task<bool> CanAccessStaffingAsync(RecruitmentActor actor, Guid requestId,
        RecruitmentOperation operation, CancellationToken ct = default)
    {
        if (operation is not (RecruitmentOperation.ReadStaffing or RecruitmentOperation.ClarifyStaffing
            or RecruitmentOperation.RequestStaffingCancellation or RecruitmentOperation.ReviewStaffing)) return false;
        var resource = await resources.ReadStaffingAsync(actor.UserId, requestId, ct);
        return resource is { } evidence && RecruitmentAccessPolicy.Allows(actor, operation, evidence);
    }

    public async Task<bool> CanSubmitStaffingAsync(RecruitmentActor actor, Guid organizationId, CancellationToken ct = default)
    {
        var resource = await resources.ReadOrganizationAsync(actor.UserId, organizationId, ct);
        return resource is { } evidence && RecruitmentAccessPolicy.Allows(actor, RecruitmentOperation.SubmitStaffing, evidence);
    }

    public async Task<bool> CanAccessApplicationAsync(RecruitmentActor actor, Guid applicationId,
        RecruitmentOperation operation, CancellationToken ct = default)
    {
        if (operation is not (RecruitmentOperation.ReadOwnApplication or RecruitmentOperation.WithdrawApplication
            or RecruitmentOperation.ManageApplications)) return false;
        var resource = await resources.ReadApplicationAsync(applicationId, ct);
        return resource is { } evidence && RecruitmentAccessPolicy.Allows(actor, operation, evidence);
    }

    public async Task<bool> CanAccessDocumentAsync(RecruitmentActor actor, Guid documentId,
        RecruitmentOperation operation, CancellationToken ct = default)
    {
        if (operation is not (RecruitmentOperation.ManageOwnDocument or RecruitmentOperation.ReadCandidateDocument)) return false;
        var resource = await resources.ReadDocumentAsync(documentId, ct);
        return resource is { } evidence && RecruitmentAccessPolicy.Allows(actor, operation, evidence);
    }
}
