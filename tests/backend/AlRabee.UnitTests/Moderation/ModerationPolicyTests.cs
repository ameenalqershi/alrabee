using AlRabee.Domain.Moderation;
namespace AlRabee.UnitTests.Moderation;

public sealed class ModerationPolicyTests
{
    [Fact]
    public void Validates_report_categories_reasons_and_terminal_states()
    {
        Assert.True(ModerationPolicy.ValidCategory("Fraud"));
        Assert.False(ModerationPolicy.ValidCategory("Unknown"));
        Assert.False(ModerationPolicy.ValidReason(" "));
        Assert.False(ModerationPolicy.ValidReason(new string('x', 2001)));
        Assert.False(ModerationPolicy.ValidReason("a\u202e"));
        Assert.True(ModerationPolicy.ValidReason("بلاغ موثق\nسبب"));
        Assert.Equal("Review", ModerationPolicy.Next("Submitted", "BeginReview"));
        Assert.Equal("Resolved", ModerationPolicy.Next("Review", "Resolve"));
        Assert.Equal("Dismissed", ModerationPolicy.Next("Review", "Dismiss"));
        Assert.Null(ModerationPolicy.Next("Submitted", "Resolve"));
        Assert.Null(ModerationPolicy.Next("Resolved", "BeginReview"));
        Assert.Null(ModerationPolicy.Next("Dismissed", "Resolve"));
    }
}
