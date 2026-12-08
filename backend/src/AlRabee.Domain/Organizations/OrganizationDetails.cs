using System.Net.Mail;
using AlRabee.Domain.Common;

namespace AlRabee.Domain.Organizations;

public sealed record OrganizationDetails
{
    private OrganizationDetails(string name, string email, string phone, string city, string? website)
    { Name = name; Email = email; Phone = phone; City = city; Website = website; }
    public string Name { get; }
    public string Email { get; }
    public string Phone { get; }
    public string City { get; }
    public string? Website { get; }

    public static Result<OrganizationDetails> Create(string? name, string? email, string? phone, string? city, string? website)
    {
        if (!Valid(name, 200) || !Valid(email, 254) || !Valid(phone, 16) || !Valid(city, 120) ||
            !MailAddress.TryCreate(email!.Trim(), out var address) || address.Address != email.Trim() ||
            !PhoneValid(phone!.Trim())) return Invalid();
        string? url = null;
        if (!string.IsNullOrWhiteSpace(website))
        {
            if (!Valid(website, 500) || !Uri.TryCreate(website.Trim(), UriKind.Absolute, out var parsed) ||
                parsed.Scheme != "https" || string.IsNullOrEmpty(parsed.Host) || !string.IsNullOrEmpty(parsed.UserInfo))
                return Invalid();
            url = website.Trim();
        }
        return Result<OrganizationDetails>.Success(new OrganizationDetails(name!.Trim(), address.Address, phone.Trim(), city!.Trim(), url));
    }

    private static bool Valid(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        !value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    private static bool PhoneValid(string phone) => phone.Length is >= 8 and <= 16 && phone[0] == '+' &&
        phone[1] is >= '1' and <= '9' && phone.Skip(1).All(c => c is >= '0' and <= '9');
    private static Result<OrganizationDetails> Invalid() => Result<OrganizationDetails>.Failure(new Error("organization.invalid", "Invalid organization contact details."));
}
