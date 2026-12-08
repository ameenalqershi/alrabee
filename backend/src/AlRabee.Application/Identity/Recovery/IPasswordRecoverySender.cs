namespace AlRabee.Application.Identity.Recovery;

public interface IPasswordRecoverySender
{
    Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken);
}
