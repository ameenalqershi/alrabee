using System.Net.Mail;

namespace AlRabee.Infrastructure.Identity;

public sealed class VerificationEmailOptions
{
    public const string SectionName = "VerificationEmail";
    public bool Enabled { get; init; }
    public string Host { get; init; } = "";
    public int Port { get; init; } = 587;
    public string Username { get; init; } = "";
    public string Password { get; init; } = "";
    public string From { get; init; } = "";

    public bool IsValid() => !Enabled ||
        (!string.IsNullOrWhiteSpace(Host) && Port is > 0 and <= 65535 &&
         !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password) &&
         MailAddress.TryCreate(From, out var address) && address.Address == From);
}
