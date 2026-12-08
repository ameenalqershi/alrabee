using System.Net.Mail;

namespace AlRabee.Application.Identity;

internal static class PublicEmail
{
    public static string? NormalizeInput(string? email)
    {
        var address = email?.Trim(' ');
        if (string.IsNullOrEmpty(address) || address.Length > 254 ||
            address.Any(c => !char.IsAscii(c) || char.IsControl(c) || char.IsWhiteSpace(c)) ||
            !MailAddress.TryCreate(address, out var parsed) ||
            !string.Equals(parsed.Address, address, StringComparison.Ordinal) ||
            parsed.User.Length > 64)
            return null;
        return address;
    }
}
