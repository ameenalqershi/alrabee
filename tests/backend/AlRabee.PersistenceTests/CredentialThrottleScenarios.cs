using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class CredentialThrottleScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options)
    {
        async Task<bool> Acquire(string scope, string client)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new PostgresCredentialThrottle(db).TryAcquireAsync(scope, client, default);
        }

        // Distinct contexts emulate replica connections to the same PostgreSQL instance.
        var attempts = await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => Acquire("sessions", "synthetic-client")));
        await using var read = new AlRabeeDbContext(options);
        var rows = await read.CredentialThrottles.AsNoTracking().Where(x => x.Scope == "sessions").ToListAsync();
        var buckets = rows.Where(x => x.Bucket != "global").ToArray();
        Assert.NotEmpty(buckets);
        Assert.All(buckets, row =>
        {
            Assert.InRange(row.Count, 1, 20);
            Assert.Equal(64, row.Bucket.Length);
            Assert.NotEqual("synthetic-client", row.Bucket);
        });
        Assert.Equal(attempts.Count(x => x), buckets.Sum(x => x.Count));
        if (rows.Select(x => x.WindowStart).Distinct().Count() == 1)
            Assert.Equal(20, attempts.Count(x => x));
        Assert.True(await Acquire("registration", "synthetic-client"));
        Assert.True(await Acquire("sessions", "another-client"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Acquire("invalid", "synthetic-client"));
        await Assert.ThrowsAsync<ArgumentException>(() => Acquire("sessions", ""));
        await new SessionRetentionService(read).PurgeExpiredAsync(DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.False(await read.CredentialThrottles.AnyAsync());
    }
}
