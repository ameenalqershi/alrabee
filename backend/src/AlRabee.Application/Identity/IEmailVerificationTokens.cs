namespace AlRabee.Application.Identity;

public interface IEmailVerificationTokens
{
    IssuedVerificationToken Issue();
    string? DigestOf(string? presentedSecret);
    bool Matches(string? presentedSecret, string? storedDigest, DateTimeOffset expiresAt);
}
