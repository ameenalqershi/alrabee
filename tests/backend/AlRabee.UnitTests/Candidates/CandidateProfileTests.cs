using AlRabee.Domain.Candidates;

namespace AlRabee.UnitTests.Candidates;

public sealed class CandidateProfileTests
{
    private static readonly DateOnly Today = new(2026, 1, 1);

    [Fact]
    public void Arabic_and_multiline_text_are_normalized_and_collections_copied()
    {
        string?[] skills = [" C# ", "العربية"];
        var profile = CandidateProfile.Create(" مطور ", "a\nb", "عدن", null, null, skills, null, Today).Value;
        skills[0] = "modified";
        Assert.Equal("مطور", profile.Headline);
        Assert.Equal("a\nb", profile.Summary);
        Assert.Equal("C#", profile.Skills[0]);
        Assert.Equal("العربية", profile.Skills[1]);
    }

    [Theory]
    [InlineData("x\0")]
    [InlineData("x\n")]
    public void Headline_rejects_controls(string value) =>
        Assert.True(CandidateProfile.Create(value, null, null, null, null, null, null, Today).IsFailure);

    [Fact]
    public void Rejects_invalid_dates_null_entries_duplicates_and_limits()
    {
        Assert.True(CandidateProfile.Create(null, null, null, [new("Company", "Role", Today.AddDays(1), null, null)], null, null, null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, null, [new("School", "Degree", Today, Today.AddDays(-1))], null, null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, [null], null, null, null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, null, null, ["SQL", "sql"], null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(new string('x', 161), null, null, null, null, null, null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, null, null, Enumerable.Repeat<string?>("x", 51).ToArray(), null, Today).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, null, null, null, new(null, null, "Unknown", false), Today).IsFailure);
    }
}
