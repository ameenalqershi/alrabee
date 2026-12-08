using AlRabee.Domain.Applications;

namespace AlRabee.UnitTests.Applications;

public sealed class ApplicationSubmissionTests
{
    [Fact]
    public void Requires_explicit_version_and_valid_document_and_bounded_cover_letter()
    {
        var id = Guid.NewGuid();
        Assert.True(ApplicationSubmission.Create(Guid.Empty, null, "cv-sharing-v1").IsFailure);
        Assert.True(ApplicationSubmission.Create(id, null, null).IsFailure);
        Assert.True(ApplicationSubmission.Create(id, null, "old").IsFailure);
        Assert.True(ApplicationSubmission.Create(id, new string('x', 8001), "cv-sharing-v1").IsFailure);
        Assert.True(ApplicationSubmission.Create(id, "bad\u0000", "cv-sharing-v1").IsFailure);
        Assert.True(ApplicationSubmission.Create(id, "bad\u202e", "cv-sharing-v1").IsFailure);
        Assert.Equal("مرحباً\nخطاب", ApplicationSubmission.Create(id, "  مرحباً\nخطاب  ", "cv-sharing-v1").Value.CoverLetter);
        Assert.Null(ApplicationSubmission.Create(id, " ", "cv-sharing-v1").Value.CoverLetter);
        Assert.Equal(8000, ApplicationSubmission.Create(id, new string('x', 8000), "cv-sharing-v1").Value.CoverLetter!.Length);
    }
}
