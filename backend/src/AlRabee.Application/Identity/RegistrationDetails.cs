namespace AlRabee.Application.Identity;

/// <summary>Validated public registration details. Never contains a password or verification token.</summary>
public sealed record RegistrationDetails(string Email, string NormalizedEmail, string DisplayName, PublicAccountKind Kind, string? PhoneNumber = null);
