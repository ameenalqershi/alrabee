namespace AlRabee.Api.Configuration;

public sealed class WebSessionOptions
{
    public const string SectionName = "WebSessions";
    public const string AccessCookie = "__Host-AlRabeeAccess";
    public const string RefreshCookie = "__Host-AlRabeeRefresh";
    public bool Enabled { get; init; }
    public string Origin { get; init; } = "";

    public bool IsValid() => !Enabled ||
        (Uri.TryCreate(Origin, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        string.IsNullOrEmpty(uri.UserInfo) && string.Equals(Origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal));
}
