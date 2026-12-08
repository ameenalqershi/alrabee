namespace AlRabee.Application.Identity.Recovery;

public interface IPasswordRecoveryStore
{
    Task<string?> IssueAsync(string normalizedEmail, IssuedVerificationToken token, CancellationToken cancellationToken);
    Task<bool> CompleteAsync(string digest, string finalHash, DateTimeOffset now, CancellationToken cancellationToken);
}
