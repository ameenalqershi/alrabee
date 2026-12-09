using AlRabee.Domain.Applications;
namespace AlRabee.UnitTests.Applications;

public sealed class StaffEvaluationPolicyTests
{
    [Fact]
    public void Evaluations_are_bounded_manual_notes_in_active_review_only()
    {
        Assert.True(StaffEvaluationPolicy.ValidNote("خبرة مرتبطة بالوظيفة\nملاحظات"));
        Assert.False(StaffEvaluationPolicy.ValidNote(null));
        Assert.False(StaffEvaluationPolicy.ValidNote(" "));
        Assert.False(StaffEvaluationPolicy.ValidNote(new string('x', 2001)));
        Assert.False(StaffEvaluationPolicy.ValidNote("a\u0000"));
        Assert.False(StaffEvaluationPolicy.ValidNote("a\u202e"));
        Assert.True(StaffEvaluationPolicy.ValidNote(new string('x', 2000)));
        foreach (var status in new[] { "Submitted", "Review", "Interview", "Accepted", "Rejected", "Withdrawn" })
        {
            Assert.True(StaffEvaluationPolicy.ValidStatus(status));
            Assert.Equal(status is "Review" or "Interview", StaffEvaluationPolicy.CanEvaluate(status));
        }
        Assert.True(StaffEvaluationPolicy.ValidStatus(null));
        Assert.False(StaffEvaluationPolicy.ValidStatus("Unknown"));
    }
}
