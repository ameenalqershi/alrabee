namespace AlRabee.Application.Identity;

/// <summary>Trusted delivery channel; false means delivery was not confirmed. Never log the secret.</summary>
public interface IVerificationEmailSender
{
    Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken = default);
}
