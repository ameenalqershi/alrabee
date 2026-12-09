using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using AlRabee.Application.Identity.Security;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Identity;

/// <summary>Database-clock fixed windows shared across replicas. Never accepts forwarded headers as identity.</summary>
public sealed class PostgresCredentialThrottle(AlRabeeDbContext db) : ICredentialThrottle
{
    public async Task<bool> TryAcquireAsync(string scope, string clientKey, CancellationToken cancellationToken)
    {
        if (scope is not ("registration" or "sessions")) throw new ArgumentOutOfRangeException(nameof(scope));
        ArgumentException.ThrowIfNullOrEmpty(clientKey);
        var bucket = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientKey)));
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = db.Database.GetDbConnection();
            // Count even rejected IP requests against the shared global budget, and avoid unbounded bucket creation.
            if (!await Acquire(connection, scope, "global", 120, cancellationToken)) return false;
            return await Acquire(connection, scope, bucket, 20, cancellationToken);
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    public async Task<bool> TryAcquireAccountAsync(string purpose, string normalizedEmail, CancellationToken cancellationToken)
    {
        var (scope, limit) = purpose switch
        {
            "public-login" => ("sessions", 5),
            "staff-login" => ("sessions", 5),
            "recovery" => ("sessions", 3),
            "verification" => ("registration", 3),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        };
        ArgumentException.ThrowIfNullOrEmpty(normalizedEmail);
        // Domain-separated from transport buckets and other account operations. No raw email is stored.
        var bucket = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("account:" + purpose + ":" + normalizedEmail.ToUpperInvariant())));
        await db.Database.OpenConnectionAsync(cancellationToken);
        try { return await Acquire(db.Database.GetDbConnection(), scope, bucket, limit, cancellationToken); }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    private static async Task<bool> Acquire(DbConnection connection, string scope, string bucket, int limit, CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO recruitment."CredentialThrottles" ("Scope", "Bucket", "WindowStart", "Count")
            VALUES (@scope, @bucket, date_trunc('minute', statement_timestamp()), 1)
            ON CONFLICT ("Scope", "Bucket", "WindowStart") DO UPDATE
            SET "Count" = recruitment."CredentialThrottles"."Count" + 1
            WHERE recruitment."CredentialThrottles"."Count" < @limit
            RETURNING "Count"
            """;
        AddParameter(command, "scope", scope);
        AddParameter(command, "bucket", bucket);
        AddParameter(command, "limit", limit);
        return await command.ExecuteScalarAsync(ct) is int;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
