using System.Data.Common;
using System.Text.Json;
using AlRabee.Infrastructure.Operations;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace AlRabee.PersistenceTests;

internal static class AuditPaginationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid staff, Guid session, DateTimeOffset now,
        Xunit.Abstractions.ITestOutputHelper output)
    {
        await using var db = new AlRabeeDbContext(options);
        var target = Guid.NewGuid();
        // Disposable DB only; synthetic events, no real user or organization data.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO recruitment."AuditEvents" ("Id","Action","TargetId","OccurredAt")
            SELECT gen_random_uuid(),'Synthetic.AuditPage',
                CASE WHEN n<=2000 THEN {target} ELSE gen_random_uuid() END,
                {now} - (n/10)*interval '1 second'
            FROM generate_series(1,42000) n
            """);
        await db.Database.ExecuteSqlRawAsync("""ANALYZE recruitment."AuditEvents" """);
        var expected = await db.AuditEvents.AsNoTracking().Where(a => a.TargetId == target && a.Action == "Synthetic.AuditPage")
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Select(a => new { a.Id, a.OccurredAt }).ToListAsync();
        Assert.Equal(2000, expected.Count);
        var capture = new AuditCapture();
        var capturedOptions = new DbContextOptionsBuilder<AlRabeeDbContext>(options).AddInterceptors(capture).Options;
        await using var reader = new AlRabeeDbContext(capturedOptions);
        var service = new EfOperationsQuery(reader, new FixedClock(now));
        // Start deep in the result set with a cursor sharing its timestamp with later rows.
        const int offset = 1903, limit = 13;
        var cursor = expected[offset - 1];
        var seen = new List<Guid>();
        var first = await service.AuditAsync(staff, session, target, "Synthetic.AuditPage", cursor.OccurredAt, cursor.Id, limit, default);
        Assert.NotNull(first);
        Assert.Equal(expected.Skip(offset).Take(limit).Select(a => a.Id), first.Items.Select(a => a.Id));
        Assert.NotNull(first.Next);
        Assert.NotEmpty(capture.Sql);
        await reader.Database.OpenConnectionAsync();
        await using (var explain = (NpgsqlCommand)reader.Database.GetDbConnection().CreateCommand())
        {
            explain.CommandText = "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + capture.Sql;
            explain.Parameters.AddRange(capture.Parameters);
            var plan = (string)(await explain.ExecuteScalarAsync())!;
            output.WriteLine("BE17_AUDIT_EXPLAIN " + plan);
            using var json = JsonDocument.Parse(plan);
            var nodes = Descendants(json.RootElement[0].GetProperty("Plan")).ToArray();
            Assert.Contains(nodes, n => n.TryGetProperty("Index Name", out var index) &&
                index.GetString() == "IX_AuditEvents_TargetId_OccurredAt_Id" &&
                n.TryGetProperty("Index Cond", out var cond) && cond.GetString()!.Contains("ROW(") && cond.GetString()!.Contains("<"));
            Assert.DoesNotContain(nodes, n => n.GetProperty("Node Type").GetString() == "Sort");
        }
        seen.AddRange(first.Items.Select(a => a.Id));
        var next = first.Next;
        for (int pages = 0; next is not null && pages < 20; pages++)
        {
            var page = await service.AuditAsync(staff, session, target, "Synthetic.AuditPage", next.OccurredAt, next.Id, limit, default);
            Assert.NotNull(page); seen.AddRange(page.Items.Select(a => a.Id)); next = page.Next;
        }
        Assert.Null(next);
        Assert.Equal(expected.Skip(offset).Select(a => a.Id), seen);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        output.WriteLine("BE17_AUDIT_PAGINATION passed: 42000 synthetic events, 2000 matching, deep cursor index bound and no skipped/duplicate rows.");
    }
    private static IEnumerable<JsonElement> Descendants(JsonElement node)
    {
        yield return node;
        if (node.TryGetProperty("Plans", out var children))
            foreach (var child in children.EnumerateArray())
                foreach (var nested in Descendants(child)) yield return nested;
    }
    private sealed class AuditCapture : DbCommandInterceptor
    {
        public string Sql { get; private set; } = "";
        public NpgsqlParameter[] Parameters { get; private set; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (command.CommandText.StartsWith("SELECT", StringComparison.Ordinal) &&
               command.CommandText.Contains("recruitment.\"AuditEvents\"") && command.CommandText.Contains("ORDER BY"))
            {
                Sql = command.CommandText;
                Parameters = command.Parameters.Cast<NpgsqlParameter>().Select(p => (NpgsqlParameter)((ICloneable)p).Clone()).ToArray();
            }
            return base.ReaderExecutingAsync(command, eventData, result, ct);
        }
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
