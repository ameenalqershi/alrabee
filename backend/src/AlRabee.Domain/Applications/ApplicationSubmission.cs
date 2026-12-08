using AlRabee.Domain.Common;
namespace AlRabee.Domain.Applications;

public sealed record ApplicationSubmission
{
    public const string ConsentVersion = "cv-sharing-v1";
    private ApplicationSubmission(Guid documentId, string? coverLetter)
    { DocumentId = documentId; CoverLetter = coverLetter; }
    public Guid DocumentId { get; }
    public string? CoverLetter { get; }
    public static Result<ApplicationSubmission> Create(Guid documentId, string? coverLetter, string? consentVersion)
    {
        if (documentId == Guid.Empty || consentVersion != ConsentVersion ||
            coverLetter is { Length: > 8000 } ||
            (coverLetter is not null && coverLetter.Any(c =>
                (char.IsControl(c) && c is not ('\r' or '\n' or '\t')) ||
                char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)))
            return Result<ApplicationSubmission>.Failure(new Error("application.invalid", "Invalid submission or CV sharing consent."));
        return Result<ApplicationSubmission>.Success(new(documentId, string.IsNullOrWhiteSpace(coverLetter) ? null : coverLetter.Trim()));
    }
}
