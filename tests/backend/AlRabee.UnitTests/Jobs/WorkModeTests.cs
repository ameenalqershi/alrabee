using AlRabee.Domain.Jobs;
using AlRabee.Domain.Staffing;
using AlRabee.Domain.Candidates;

namespace AlRabee.UnitTests.Jobs;

public sealed class WorkModeTests
{
    [Theory]
    [InlineData("OnSite")]
    [InlineData("Remote")]
    [InlineData("Hybrid")]
    [InlineData(null)]
    public void Known_or_unspecified_work_mode_roundtrips(string? mode)
    {
        Assert.Equal(mode, StaffingDetails.Create("Developer", 1, "عدن", "FullTime", "Synthetic", mode).Value.WorkMode);
        Assert.Equal(mode, JobDetails.Create("Developer", "Synthetic", "عدن", "PartTime", null, DateTimeOffset.UnixEpoch, workMode: mode).Value.WorkMode);
    }
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("remote")]
    [InlineData("Unknown")]
    public void Invalid_explicit_mode_is_rejected(string mode)
    {
        Assert.True(StaffingDetails.Create("Developer", 1, "عدن", "FullTime", "Synthetic", mode).IsFailure);
        Assert.True(JobSearchCriteria.Create(null, null, null, null, null, null, null, workMode: mode).IsFailure);
        Assert.True(CandidateProfile.Create(null, null, null, null, null, null, new(null, null, null, false, mode), new DateOnly(2026, 1, 1)).IsFailure);
    }
    [Fact]
    public void Remote_can_be_unrestricted_but_other_modes_require_city()
    {
        Assert.Equal("", StaffingDetails.Create("Developer", 1, "", "FullTime", "Synthetic", "Remote").Value.City);
        Assert.True(StaffingDetails.Create("Developer", 1, "", "FullTime", "Synthetic", "Hybrid").IsFailure);
        Assert.True(StaffingDetails.Create("Developer", 1, "", "FullTime", "Synthetic", "OnSite").IsFailure);
        Assert.True(StaffingDetails.Create("Developer", 1, "", "FullTime", "Synthetic").IsFailure);
    }
    [Fact]
    public void Combined_values_normalize_deduplicate_and_bound_raw_counts()
    {
        var result = JobSearchCriteria.CreateCombined("إِدَارَة", ["عَدَن", "عدن", "صنعاء"], ["FullTime", "PartTime"], null, null, null, 20, ["تِقْنِيَة", "تقنية"], 3, ["Remote", "Hybrid", "Remote"]).Value;
        Assert.Equal("ادارة", result.Query); Assert.Equal(2, result.Cities.Count);
        Assert.Equal(new[] { "تقنية" }, result.Categories); Assert.Equal(new[] { "Hybrid", "Remote" }, result.WorkModes);
        Assert.True(JobSearchCriteria.CreateCombined(null, [], [], null, null, null, 20, [], null, Enumerable.Repeat("Remote", 11).ToArray()).IsFailure);
        Assert.True(JobSearchCriteria.CreateCombined(null, [new string('x', 121)], [], null, null, null, 20, [], null, []).IsFailure);
        Assert.True(JobSearchCriteria.CreateCombined(null, [""], [], null, null, null, 20, [], null, []).IsFailure);
    }
    [Fact]
    public void Legacy_preference_does_not_infer_mode()
    {
        CandidatePreferences Read(CandidatePreferences p) => CandidateProfile.Create(null, null, null, null, null, null, p, new DateOnly(2026, 1, 1)).Value.Preferences;
        Assert.Null(Read(new(null, null, null, true)).WorkMode);
        Assert.True(Read(new(null, null, null, true)).Remote);
        Assert.True(Read(new(null, null, null, false, "Remote")).Remote);
        Assert.False(Read(new(null, null, null, true, "Hybrid")).Remote);
    }
}
