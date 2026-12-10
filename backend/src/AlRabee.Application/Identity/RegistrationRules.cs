using AlRabee.Domain.Common;

namespace AlRabee.Application.Identity;

public static class RegistrationRules
{
    public const int MinimumPasswordLength = 12;
    public const int MaximumPasswordLength = 128;

    public static Result<RegistrationDetails> Validate(string? email, string? displayName, string? accountKind, string? password, string? phoneNumber = null)
    {
        var address = PublicEmail.NormalizeInput(email);
        if (address is null)
            return Reject("registration.invalid_email", "Enter a valid email address.");

        var name = displayName?.Trim();
        if (!ValidDisplayName(displayName))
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

        if (phoneNumber is not null && !ValidPhoneNumber(phoneNumber))
            return Reject("registration.invalid_phone", "Enter a valid contact phone number.");
        return Result<RegistrationDetails>.Success(new RegistrationDetails(address, address.ToUpperInvariant(), name!, kind.Value, phoneNumber));
    }

    public static bool ValidDisplayName(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 160 && !value.Any(char.IsControl);

    // Optional, unverified contact only. No country inference, uniqueness or authentication semantics.
    public static bool ValidPhoneNumber(string value)
    {
        var digits = value.AsSpan();
        if (digits.Length > 0 && digits[0] == '+') digits = digits[1..];
        if (digits.Length is < 7 or > 15) return false;
        foreach (var c in digits) if (c is < '0' or > '9') return false;
        return true;
    }

    internal static bool IsValidPassword(string? password) =>
        password is not null && password.Length is >= MinimumPasswordLength and <= MaximumPasswordLength &&
        !string.IsNullOrWhiteSpace(password) && !password.Any(char.IsControl);

    private static Result<RegistrationDetails> Reject(string code, string message) =>
        Result<RegistrationDetails>.Failure(new Error(code, message));
}
