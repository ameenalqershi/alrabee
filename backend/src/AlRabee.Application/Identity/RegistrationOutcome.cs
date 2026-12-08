namespace AlRabee.Application.Identity;

/// <summary>Internal delivery result; never expose or serialize as an HTTP response.</summary>
public sealed class RegistrationOutcome(IssuedVerificationToken? deliveryToken)
{
    public IssuedVerificationToken? DeliveryToken { get; } = deliveryToken;
}
