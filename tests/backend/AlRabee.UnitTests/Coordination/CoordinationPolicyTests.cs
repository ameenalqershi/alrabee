using AlRabee.Domain.Coordination;
namespace AlRabee.UnitTests.Coordination;

public sealed class CoordinationPolicyTests
{
    [Fact]
    public void Timezone_offset_and_transition_rules_are_explicit()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var start = now.AddHours(1).ToOffset(TimeSpan.FromHours(3)); var end = start.AddMinutes(30);
        Assert.True(CoordinationPolicy.Appointment(start, 30, "Asia/Aden", "Remote", "Synthetic", now));
        Assert.False(CoordinationPolicy.Appointment(start.ToUniversalTime(), 30, "Asia/Aden", "Remote", "Synthetic", now));
        Assert.False(CoordinationPolicy.Appointment(start, 30, "Not/AZone", "Remote", "Synthetic", now));
        Assert.False(CoordinationPolicy.Appointment(start, 5, "Asia/Aden", "Remote", "Synthetic", now));
        Assert.False(CoordinationPolicy.Appointment(now, 30, "Asia/Aden", "Remote", "Synthetic", now));
        Assert.False(CoordinationPolicy.Text("a\u202e", 100));
        Assert.Equal("Confirmed", CoordinationPolicy.Next("Invited", "Confirm", false, start, end, now));
        Assert.Null(CoordinationPolicy.Next("Invited", "Confirm", false, start, end, start));
        Assert.Equal("Declined", CoordinationPolicy.Next("Confirmed", "Decline", false, start, end, now));
        Assert.Null(CoordinationPolicy.Next("Confirmed", "Complete", true, start, end, now));
        Assert.Equal("Completed", CoordinationPolicy.Next("Confirmed", "Complete", true, start, end, end));
        Assert.Null(CoordinationPolicy.Next("Confirmed", "Cancel", false, start, end, now));
    }
}
