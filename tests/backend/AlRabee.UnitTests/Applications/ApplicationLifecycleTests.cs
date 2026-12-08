using AlRabee.Domain.Applications;

namespace AlRabee.UnitTests.Applications;

public sealed class ApplicationLifecycleTests
{
    [Fact]
    public void Exhaustive_role_and_state_transition_matrix()
    {
        var staff = new Dictionary<(string, ApplicationCommand), string>
        {
            [("Submitted", ApplicationCommand.BeginReview)] = "Review",
            [("Review", ApplicationCommand.MarkInterview)] = "Interview",
            [("Review", ApplicationCommand.Reject)] = "Rejected",
            [("Interview", ApplicationCommand.Reject)] = "Rejected",
            [("Interview", ApplicationCommand.Accept)] = "Accepted"
        };
        foreach (var state in new[] { "Submitted", "Review", "Interview", "Accepted", "Rejected", "Withdrawn", "Unknown" })
            foreach (var command in Enum.GetValues<ApplicationCommand>().Append((ApplicationCommand)99))
            {
                Assert.Equal(staff.GetValueOrDefault((state, command)), ApplicationLifecycle.Next(state, command, false));
                Assert.Equal(command == ApplicationCommand.Withdraw && state is ("Submitted" or "Review" or "Interview") ? "Withdrawn" : null,
                    ApplicationLifecycle.Next(state, command, true));
            }
        Assert.True(ApplicationLifecycle.ValidStaffReason("سبب القرار"));
        Assert.False(ApplicationLifecycle.ValidStaffReason(null));
        Assert.False(ApplicationLifecycle.ValidStaffReason(" "));
        Assert.False(ApplicationLifecycle.ValidStaffReason(new string('x', 1001)));
        Assert.False(ApplicationLifecycle.ValidStaffReason("bad\nreason"));
        Assert.False(ApplicationLifecycle.ValidStaffReason("bad\u202e"));
    }
}
