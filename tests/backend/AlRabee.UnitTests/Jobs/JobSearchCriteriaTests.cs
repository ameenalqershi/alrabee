using AlRabee.Domain.Jobs;

namespace AlRabee.UnitTests.Jobs;

public sealed class JobSearchCriteriaTests
{
    [Theory]
    [InlineData("إِدَارَة", "ادارة")]
    [InlineData("أَحْمَد", "احمد")]
    [InlineData("مُهَنْدِس", "مهندس")]
    [InlineData("عَلَى", "علي")]
    [InlineData("DevOps", "devops")]
    [InlineData("مــطور", "مطور")]
    public void Normalizes_arabic_and_case(string input, string expected) =>
        Assert.Equal(expected, JobSearchCriteria.Normalize(input));

    [Fact]
    public void Bounds_input_and_requires_complete_cursor()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(20, JobSearchCriteria.Create(null, null, null, null, null, null, null).Value.Limit);
        Assert.Equal("ادارة", JobSearchCriteria.Create(" إِدَارَة ", "عَدَن", "FullTime", null, now, Guid.NewGuid(), 1).Value.Query);
        Assert.True(JobSearchCriteria.Create("ا", null, null, null, null, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(new string('x', 101), null, null, null, null, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, " ", null, null, null, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, "Invalid", null, null, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, now, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, Guid.NewGuid(), null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, now, Guid.Empty, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, null, 0).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, null, 51).IsFailure);
        Assert.True(JobSearchCriteria.Create("a\u0000b", null, null, null, null, null, null).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, null, null, experienceYears: -1).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, null, null, category: "ـ").IsFailure);
        Assert.Equal("تقنية", JobSearchCriteria.Create(null, null, null, null, null, null, null, category: "تِقْنِيَة").Value.Category);
    }
}
