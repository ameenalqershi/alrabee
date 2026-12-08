using System.Net.Mail;
using AlRabee.Domain.Common;

namespace AlRabee.Application.Identity;

public static class RegistrationRules
{
    public const int MinimumPasswordLength = 12;
    public const int MaximumPasswordLength = 128;

    public static Result<RegistrationDetails> Validate(string? email, string? displayName, string? accountKind, string? password)
    {
        // This initial version accepts ASCII email addresses; IDN domains may use their punycode form.
        var address = email?.Trim(' ');
        if (string.IsNullOrEmpty(address) || address.Length > 254 ||
            address.Any(c => !char.IsAscii(c) || char.IsControl(c) || char.IsWhiteSpace(c)) ||
            !MailAddress.TryCreate(address, out var parsed) ||
            !string.Equals(parsed.Address, address, StringComparison.Ordinal) ||
            parsed.User.Length > 64)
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

        if (password is null || password.Length < MinimumPasswordLength || password.Length > MaximumPasswordLength ||
            string.IsNullOrWhiteSpace(password) || password.Any(char.IsControl))
            return Reject("registration.invalid_password", "Password must contain 12 to 128 characters and no control characters.");

        return Result<RegistrationDetails>.Success(new RegistrationDetails(address, address.ToUpperInvariant(), name, kind.Value));
    }

    private static Result<RegistrationDetails> Reject(string code, string message) =>
        Result<RegistrationDetails>.Failure(new Error(code, message));
}
