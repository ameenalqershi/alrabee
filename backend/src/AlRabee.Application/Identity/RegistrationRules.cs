using AlRabee.Domain.Common;

namespace AlRabee.Application.Identity;

public static class RegistrationRules
{
    public const int MinimumPasswordLength = 12;
    public const int MaximumPasswordLength = 128;

    public static Result<RegistrationDetails> Validate(string? email, string? displayName, string? accountKind, string? password)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null)
            return Reject("registration.invalid_email", "Enter a valid email address.");

        var name = displayName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160 ||
            displayName!.Any(char.IsControl))
            return Reject("registration.invalid_name", "Enter a valid display name.");

        var kind = accountKind switch
        {
            "Candidate" => PublicAccountKind.Candidate,
            "Employer" => PublicAccountKind.Employer,
            _ => (PublicAccountKind?)null
        };
        if (kind is null)
            return Reject("registration.invalid_account_kind", "Select a public account type.");

        if (!IsValidPassword(password))
            return Reject("registration.invalid_password", "Password must contain 12 to 128 characters and no control characters.");

        return Result<RegistrationDetails>.Success(new RegistrationDetails(address, address.ToUpperInvariant(), name, kind.Value));
    }

    internal static bool IsValidPassword(string? password) =>
        password is not null && password.Length is >= MinimumPasswordLength and <= MaximumPasswordLength &&
        !string.IsNullOrWhiteSpace(password) && !password.Any(char.IsControl);

    private static Result<RegistrationDetails> Reject(string code, string message) =>
        Result<RegistrationDetails>.Failure(new Error(code, message));
}
