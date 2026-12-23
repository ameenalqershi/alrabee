using System.Net.Mail;
using AlRabee.Domain.Common;

namespace AlRabee.Domain.Organizations;

public sealed record OrganizationDetails
{
    public const int SectorMaximumLength = 80;
    public const int SummaryMaximumLength = 600;
    private OrganizationDetails(string name, string email, string phone, string city, string? website, string? sector, string? summary, bool publicListing)
    { Name = name; Email = email; Phone = phone; City = city; Website = website; Sector = sector; Summary = summary; PublicListing = publicListing; }
    public string Name { get; }
    public string Email { get; }
    public string Phone { get; }
    public string City { get; }
    public string? Website { get; }
    /// <summary>Optional public sector label shown only when the organization opts into the public directory.</summary>
    public string? Sector { get; }
    /// <summary>Optional public description shown only when the organization opts into the public directory.</summary>
    public string? Summary { get; }
    /// <summary>Explicit employer consent to list the verified organization in the public company directory.</summary>
    public bool PublicListing { get; }

    public static Result<OrganizationDetails> Create(string? name, string? email, string? phone, string? city, string? website,
        string? sector = null, string? summary = null, bool publicListing = false)
    {
        if (!Optional(sector, SectorMaximumLength) || !OptionalText(summary, SummaryMaximumLength)) return Invalid();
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
        return Result<OrganizationDetails>.Success(new OrganizationDetails(name!.Trim(), address.Address, phone.Trim(), city!.Trim(), url,
            Normalize(sector), Normalize(summary), publicListing));
    }

    private static bool Valid(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max &&
        !value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    private static bool Optional(string? value, int max) => string.IsNullOrWhiteSpace(value) || Valid(value, max);
    // Multi-line public summaries may contain line breaks but no other control or format characters.
    private static bool OptionalText(string? value, int max) => string.IsNullOrWhiteSpace(value) || (value.Length <= max &&
        !value.Any(c => (char.IsControl(c) && c is not ('\n' or '\r')) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format));
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool PhoneValid(string phone) => phone.Length is >= 8 and <= 16 && phone[0] == '+' &&
        phone[1] is >= '1' and <= '9' && phone.Skip(1).All(c => c is >= '0' and <= '9');
    private static Result<OrganizationDetails> Invalid() => Result<OrganizationDetails>.Failure(new Error("organization.invalid", "Invalid organization contact details."));
}
