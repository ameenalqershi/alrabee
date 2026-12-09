namespace AlRabee.Api.Configuration;

public sealed class WebSessionOptions
{
    public const string SectionName = "WebSessions";
    public const string AccessCookie = "__Host-AlRabeeAccess";
    public const string RefreshCookie = "__Host-AlRabeeRefresh";
    public bool Enabled { get; init; }
    public string Origin { get; init; } = "";
    public string KeyRingDirectory { get; init; } = "";
    public string KeyEncryptionCertificatePath { get; init; } = "";
    public string KeyEncryptionCertificatePassword { get; init; } = "";
    // A second certificate is used for decryption only during an operator-controlled transition.
    public string KeyDecryptionCertificatePath { get; init; } = "";
    public string KeyDecryptionCertificatePassword { get; init; } = "";

    public bool HasAdditionalDecryptionCertificate() => !string.IsNullOrEmpty(KeyDecryptionCertificatePath) ||
        !string.IsNullOrEmpty(KeyDecryptionCertificatePassword);

    public bool HasValidDecryptionCertificateConfiguration() => !HasAdditionalDecryptionCertificate() ||
        (HasSharedKeyConfiguration() && Path.IsPathFullyQualified(KeyDecryptionCertificatePath) &&
         !string.IsNullOrEmpty(KeyDecryptionCertificatePassword));

    public bool HasSharedKeyConfiguration() => Path.IsPathFullyQualified(KeyRingDirectory) &&
        Path.IsPathFullyQualified(KeyEncryptionCertificatePath) && !string.IsNullOrEmpty(KeyEncryptionCertificatePassword);

    public bool IsValid() => !Enabled ||
        (Uri.TryCreate(Origin, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        string.IsNullOrEmpty(uri.UserInfo) && string.Equals(Origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal));
}
