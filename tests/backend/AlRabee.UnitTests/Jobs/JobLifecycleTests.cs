using AlRabee.Domain.Authorization;
using AlRabee.Domain.Jobs;

namespace AlRabee.UnitTests.Jobs;

public sealed class JobLifecycleTests
{
    [Fact]
    public void All_transitions_are_explicit()
    {
        var allowed = new Dictionary<(string, JobCommand), string>
        {
            [("Draft", JobCommand.SubmitForPublication)] = "Pending",
            [("Pending", JobCommand.Publish)] = "Published",
            [("Pending", JobCommand.Reject)] = "Rejected",
            [("Draft", JobCommand.Close)] = "Closed",
            [("Pending", JobCommand.Close)] = "Closed",
            [("Published", JobCommand.Close)] = "Closed"
        };
        foreach (var status in new[] { "Draft", "Pending", "Published", "Closed", "Rejected", "Unknown" })
            foreach (var command in Enum.GetValues<JobCommand>().Append((JobCommand)99))
                Assert.Equal(allowed.GetValueOrDefault((status, command)), JobLifecycle.Next(status, command));
        Assert.Equal(StaffPermission.PrepareJob, JobLifecycle.RequiredPermission(JobCommand.SubmitForPublication));
        Assert.Equal(StaffPermission.PublishJob, JobLifecycle.RequiredPermission(JobCommand.Publish));
        Assert.Equal(StaffPermission.PublishJob, JobLifecycle.RequiredPermission(JobCommand.Reject));
        Assert.Equal(StaffPermission.CloseJob, JobLifecycle.RequiredPermission(JobCommand.Close));
        Assert.Null(JobLifecycle.RequiredPermission((JobCommand)99));
        Assert.False(JobLifecycle.CanEdit("Closed"));
        Assert.False(JobLifecycle.CanEdit("Rejected"));
        Assert.True(JobLifecycle.CanEdit("Published"));
    }

    [Fact]
    public void Validates_job_content_and_future_expiry()
    {
        var now = DateTimeOffset.UnixEpoch.AddYears(50);
        Assert.True(JobDetails.Create("مطور", "خبرة في البرمجة", "عدن", "FullTime", now.AddDays(5), now).IsSuccess);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", null, now).IsSuccess);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", null, now, "تقنية", 2).IsSuccess);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", null, now, " ", 2).IsFailure);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", null, now, "تقنية", 51).IsFailure);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", now, now).IsFailure);
        Assert.True(JobDetails.Create("مطور", "Description", "عدن", "FullTime", now.AddYears(2), now).IsFailure);
        Assert.True(JobDetails.Create("", "Description", "عدن", "FullTime", null, now).IsFailure);
        Assert.False(JobLifecycle.ValidReason("bad\nreason"));
        Assert.True(JobLifecycle.ValidReason("Approved by reviewer"));
    }
}
