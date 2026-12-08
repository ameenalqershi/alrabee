using Microsoft.Extensions.Options;
using Npgsql;

namespace AlRabee.Infrastructure.Readiness;

/// <summary>Owns a single connection pool when database checks are enabled.</summary>
public sealed class RuntimePostgresDataSource : IDisposable
{
    public NpgsqlDataSource? DataSource { get; }

    public RuntimePostgresDataSource(IOptions<RuntimeDependencyOptions> options)
    {
        var settings = options.Value;
        if (!settings.Enabled)
            return;

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = settings.PostgresHost,
            Port = settings.PostgresPort,
            Database = settings.PostgresDatabase,
            Username = settings.PostgresUsername,
            Password = settings.PostgresPassword,
            Timeout = 3,
            CommandTimeout = 3,
            IncludeErrorDetail = false,
            PersistSecurityInfo = false,
            SslMode = settings.VerifyPostgresTls ? SslMode.VerifyFull : SslMode.Prefer
        };
        if (!string.IsNullOrEmpty(settings.PostgresRootCertificate)) connection.RootCertificate = settings.PostgresRootCertificate;
        DataSource = NpgsqlDataSource.Create(connection.ConnectionString);
    }

    public void Dispose() => DataSource?.Dispose();
}
