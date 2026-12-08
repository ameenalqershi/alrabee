namespace AlRabee.Infrastructure.Readiness;

/// <summary>Explicit development/runtime dependency configuration. Secrets come from the environment.</summary>
public sealed class RuntimeDependencyOptions
{
    public const string SectionName = "RuntimeDependencies";
    public bool Enabled { get; init; }
    public bool RequireCurrentSchema { get; init; }
    public string PostgresHost { get; init; } = "";
    public int PostgresPort { get; init; } = 5432;
    public string PostgresDatabase { get; init; } = "";
    public string PostgresUsername { get; init; } = "";
    public string PostgresPassword { get; init; } = "";
    public bool VerifyPostgresTls { get; init; }
    public string PostgresRootCertificate { get; init; } = "";
    public string StorageRoot { get; init; } = "";

    public bool IsValid() => !Enabled ||
        (!string.IsNullOrWhiteSpace(PostgresHost) &&
         PostgresPort is > 0 and <= 65535 &&
         !string.IsNullOrWhiteSpace(PostgresDatabase) &&
         !string.IsNullOrWhiteSpace(PostgresUsername) &&
         !string.IsNullOrWhiteSpace(PostgresPassword) &&
         !string.IsNullOrWhiteSpace(StorageRoot) &&
         Path.IsPathFullyQualified(StorageRoot) && (!VerifyPostgresTls || string.IsNullOrEmpty(PostgresRootCertificate) || Path.IsPathFullyQualified(PostgresRootCertificate)));
}
