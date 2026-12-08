namespace AlRabee.Api.Configuration;

public sealed class StaffAuthenticationOptions
{
    public const string SectionName = "StaffAuthentication";
    public bool Enabled { get; init; }
    public bool WebEnabled { get; init; }
    public string WebOrigin { get; init; } = "";
    public const string AccessCookie = "__Host-AlRabeeStaffAccess";

    public bool IsValid() => !WebEnabled || (Enabled && Uri.TryCreate(WebOrigin, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo) &&
        string.Equals(WebOrigin, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal));
}
