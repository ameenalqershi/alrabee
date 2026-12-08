namespace AlRabee.Application.Identity;

/// <summary>Transient delivery only; never serialize as a public response.</summary>
public sealed class VerificationDelivery(string email, IssuedVerificationToken token)
{
    public string Email { get; } = email;
    public IssuedVerificationToken Token { get; } = token;
}
