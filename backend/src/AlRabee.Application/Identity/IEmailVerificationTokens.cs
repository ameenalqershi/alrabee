namespace AlRabee.Application.Identity;

public interface IEmailVerificationTokens
{
    IssuedVerificationToken Issue();
    bool Matches(string? presentedSecret, string? storedDigest, DateTimeOffset expiresAt);
}
