using AlRabee.Domain.Organizations;

namespace AlRabee.UnitTests.Organizations;

public sealed class OrganizationTests
{
    [Fact]
    public void Arabic_organization_and_contact_fields_are_validated()
    {
        var result = OrganizationDetails.Create(" شركة الربيع ", "office@example.invalid", "+967777123456", "عدن", "https://example.invalid");
        Assert.True(result.IsSuccess);
        Assert.Equal("شركة الربيع", result.Value.Name);
        Assert.Equal("عدن", result.Value.City);
        Assert.Equal("+967777123456", result.Value.Phone);
    }

    [Theory]
    [InlineData("Person <a@example.invalid>", "+967777123456", null)]
    [InlineData("bad", "+967777123456", null)]
    [InlineData("a@example.invalid", "777123456", null)]
    [InlineData("a@example.invalid", "+012345678", null)]
    [InlineData("a@example.invalid", "+967777123456", "http://example.invalid")]
    [InlineData("a@example.invalid", "+967777123456", "https://user@example.invalid")]
    public void Invalid_contact_is_rejected(string email, string phone, string? url) =>
        Assert.True(OrganizationDetails.Create("Test", email, phone, "Aden", url).IsFailure);

    [Fact]
    public void Administrative_transition_matrix_is_closed()
    {
        var allowed = new HashSet<(string, string)> { ("Pending", "Verified"), ("Pending", "Suspended"),
            ("Verified", "Suspended"), ("Suspended", "Pending") };
        foreach (var from in new[] { "Pending", "Verified", "Suspended", "Invalid" })
            foreach (var to in new[] { "Pending", "Verified", "Suspended", "Invalid" })
                Assert.Equal(allowed.Contains((from, to)), OrganizationReviewPolicy.Allows(from, to));
        Assert.False(OrganizationReviewPolicy.ValidReason(null));
        Assert.False(OrganizationReviewPolicy.ValidReason("bad\nreason"));
        Assert.True(OrganizationReviewPolicy.ValidReason("Reviewed"));
    }
}
