namespace AlRabee.Application.Metrics;

public sealed record StaffingCounts(long Total, long Submitted, long UnderReview, long NeedsInformation, long Approved, long Rejected, long CancellationRequested, long Cancelled);
public sealed record EmployerDashboard(DateTimeOffset AsOf, StaffingCounts Staffing);
public sealed record AdvertisementCounts(long Total, long Draft, long Pending, long Published, long Closed, long Rejected, long PubliclyVisible);
public sealed record ApplicationCounts(long Total, long Submitted, long Review, long Interview, long Accepted, long Rejected, long Withdrawn);
public sealed record InterviewCounts(long Total, long Invited, long Confirmed, long Declined, long Cancelled, long Completed);
public sealed record StaffDashboard(DateTimeOffset AsOf, StaffingCounts Staffing, AdvertisementCounts Advertisements, ApplicationCounts Applications, InterviewCounts Interviews);

public interface IRecruitmentDashboard
{
    Task<EmployerDashboard?> EmployerAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct);
    Task<StaffDashboard?> StaffAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct);
}
