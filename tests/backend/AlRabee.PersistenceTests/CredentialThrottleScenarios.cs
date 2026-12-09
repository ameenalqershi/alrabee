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
        async Task<bool> Target(string purpose, string email)
        {
            await using var db = new AlRabeeDbContext(options);
            return await new PostgresCredentialThrottle(db).TryAcquireAccountAsync(purpose, email, default);
        }
        var targetAttempts = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Target("public-login",
            i % 2 == 0 ? "synthetic@example.invalid" : "SYNTHETIC@EXAMPLE.INVALID")));
        var targetRows = await read.CredentialThrottles.AsNoTracking().Where(x => x.Scope == "sessions" && x.Bucket != "global").ToListAsync();
        var targetBucket = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("account:public-login:SYNTHETIC@EXAMPLE.INVALID")));
        var targetWindows = targetRows.Where(x => x.Bucket == targetBucket).ToArray();
        Assert.NotEmpty(targetWindows);
        Assert.All(targetWindows, x => Assert.InRange(x.Count, 1, 5));
        Assert.Equal(targetAttempts.Count(x => x), targetWindows.Sum(x => x.Count));
        if (targetWindows.Length == 1) Assert.Equal(5, targetAttempts.Count(x => x));
        // Staff and public account buckets remain independent, but all staff clients share one normalized account budget.
        var staffAttempts = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Target("staff-login",
            i % 2 == 0 ? "synthetic@example.invalid" : "SYNTHETIC@EXAMPLE.INVALID")));
        var staffBucket = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("account:staff-login:SYNTHETIC@EXAMPLE.INVALID")));
        var staffWindows = await read.CredentialThrottles.AsNoTracking().Where(x => x.Scope == "sessions" && x.Bucket == staffBucket).ToListAsync();
        Assert.NotEmpty(staffWindows);
        Assert.All(staffWindows, x => Assert.InRange(x.Count, 1, 5));
        Assert.Equal(staffAttempts.Count(x => x), staffWindows.Sum(x => x.Count));
        if (staffWindows.Count == 1) Assert.Equal(5, staffAttempts.Count(x => x));
        Assert.NotEqual(targetBucket, staffBucket);
        Assert.True(await Target("staff-login", "another@example.invalid"));
        Assert.True(await Target("public-login", "another@example.invalid"));
        Assert.True(await Target("recovery", "synthetic@example.invalid"));
        Assert.True(await Target("verification", "synthetic@example.invalid"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Target("invalid", "synthetic@example.invalid"));
        await new SessionRetentionService(read).PurgeExpiredAsync(DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.False(await read.CredentialThrottles.AnyAsync());
    }
}
