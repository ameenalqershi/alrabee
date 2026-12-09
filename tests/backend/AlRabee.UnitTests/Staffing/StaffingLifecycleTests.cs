using AlRabee.Domain.Staffing;

namespace AlRabee.UnitTests.Staffing;

public sealed class StaffingLifecycleTests
{
    [Fact]
    public void Transition_matrix_is_exhaustively_deny_by_default()
    {
        var allowed = new Dictionary<(string, StaffingCommand, bool), string>
        {
            [("Submitted", StaffingCommand.BeginReview, true)] = "UnderReview",
            [("UnderReview", StaffingCommand.RequestInformation, true)] = "NeedsInformation",
            [("UnderReview", StaffingCommand.Approve, true)] = "Approved",
            [("UnderReview", StaffingCommand.Reject, true)] = "Rejected",
            [("NeedsInformation", StaffingCommand.Clarify, false)] = "Submitted",
            [("Submitted", StaffingCommand.RequestCancellation, false)] = "CancellationRequested",
            [("UnderReview", StaffingCommand.RequestCancellation, false)] = "CancellationRequested",
            [("NeedsInformation", StaffingCommand.RequestCancellation, false)] = "CancellationRequested",
            [("Approved", StaffingCommand.RequestCancellation, false)] = "CancellationRequested",
            [("CancellationRequested", StaffingCommand.Cancel, true)] = "Cancelled",
            [("CancellationRequested", StaffingCommand.BeginReview, true)] = "UnderReview"
        };
        foreach (var status in new[] { "Submitted", "UnderReview", "NeedsInformation", "Approved", "Rejected", "CancellationRequested", "Cancelled", "Unknown" })
            foreach (var command in Enum.GetValues<StaffingCommand>().Append((StaffingCommand)99))
                foreach (var staff in new[] { false, true })
                    Assert.Equal(allowed.GetValueOrDefault((status, command, staff)), StaffingLifecycle.Next(status, command, staff));
    }

    [Fact]
    public void Validates_arabic_content_and_headcount_bounds()
    {
        var valid = StaffingDetails.Create(" مطور ", 3, "عدن", "FullTime", "خبرة\nC#");
        Assert.True(valid.IsSuccess);
        Assert.Equal("مطور", valid.Value.Title);
        foreach (var count in new[] { 0, -1, 1001 })
            Assert.True(StaffingDetails.Create("Engineer", count, "Aden", "FullTime", "Requirements").IsFailure);
        Assert.True(StaffingDetails.Create("a\0", 1, "Aden", "FullTime", "Requirements").IsFailure);
        Assert.True(StaffingDetails.Create("Engineer", 1, "Aden", "Unknown", "Requirements").IsFailure);
        Assert.True(StaffingDetails.Create("Engineer", 1, "Aden", "FullTime", new string('a', 16001)).IsFailure);
        Assert.False(StaffingLifecycle.ValidReason(null));
        Assert.False(StaffingLifecycle.ValidReason("a\0"));
        Assert.True(StaffingLifecycle.ValidReason("سبب\nمراجعة"));
    }
}
