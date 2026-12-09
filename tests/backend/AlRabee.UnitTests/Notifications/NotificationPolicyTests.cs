using AlRabee.Domain.Notifications;
namespace AlRabee.UnitTests.Notifications;

public sealed class NotificationPolicyTests
{
    [Fact]
    public void Known_events_use_safe_fixed_messages_and_retry_is_bounded()
    {
        foreach (var state in new[] { "Submitted", "Review", "Interview", "Accepted", "Rejected", "Withdrawn" })
            Assert.False(string.IsNullOrWhiteSpace(NotificationPolicy.Message("Application." + state)));
        Assert.Null(NotificationPolicy.Message("Unknown"));
        Assert.Equal(new[] { 30d, 60d, 120d, 240d, 480d }, Enumerable.Range(1, 5).Select(i => NotificationPolicy.RetryDelay(i).TotalSeconds));
        Assert.Equal(5, NotificationPolicy.MaximumAttempts);
    }
}
