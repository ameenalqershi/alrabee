using AlRabee.Domain.Candidates;

namespace AlRabee.UnitTests.Candidates;

public sealed class CvPolicyTests
{
    [Theory]
    [InlineData("cv.pdf", true)]
    [InlineData("سيرة ذاتية.PDF", true)]
    [InlineData("../cv.pdf", false)]
    [InlineData("..\\cv.pdf", false)]
    [InlineData("a.pdf.exe", false)]
    [InlineData("a\n.pdf", false)]
    [InlineData("a\u202e.pdf", false)]
    [InlineData(".pdf", false)]
    [InlineData(null, false)]
    public void File_name_is_display_metadata_only(string? name, bool expected) =>
        Assert.Equal(expected, CvPolicy.ValidName(name));

    [Fact]
    public void Signature_and_size_checks_are_bounded()
    {
        Assert.True(CvPolicy.LooksLikePdf("%PDF-1.7"u8));
        Assert.False(CvPolicy.LooksLikePdf("not pdf"u8));
        Assert.False(CvPolicy.LooksLikePdf("%PDF-"u8));
        var bytes = new byte[CvPolicy.MaximumBytes + 1];
        "%PDF-1.7"u8.CopyTo(bytes);
        Assert.False(CvPolicy.LooksLikePdf(bytes));
    }
}
