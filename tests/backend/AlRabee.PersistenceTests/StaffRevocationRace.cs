using System.Security.Cryptography;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

// Uses an isolated synthetic session so existing scenario credentials remain unchanged.
internal static class StaffRevocationRace
{
    public static async Task VerifyAsync<T>(DbContextOptions<AlRabeeDbContext> options, Guid actor, DateTimeOffset now,
        Func<AlRabeeDbContext, Guid, CancellationToken, Task<T>> invoke, Action<T> assertDenied)
    {
        var session = Guid.NewGuid();
        await using var observer = new AlRabeeDbContext(options);
        observer.StaffSessions.Add(new StaffSessionRecord
        {
            Id = session,
            UserId = actor,
            Digest = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            CreatedAt = now.AddMinutes(-1),
            ExpiresAt = now.AddMinutes(10)
        });
        await observer.SaveChangesAsync();
        await using var blocker = new AlRabeeDbContext(options);
        await using var reader = new AlRabeeDbContext(options);
        await using var revocation = await blocker.Database.BeginTransactionAsync();
        await blocker.StaffSessions.Where(s => s.Id == session).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
        await reader.Database.OpenConnectionAsync();
        var pid = await reader.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pending = invoke(reader, session, deadline.Token);
        try
        {
            var blocked = false;
            while (!pending.IsCompleted && !deadline.IsCancellationRequested)
            {
                blocked = await observer.Database.SqlQuery<int>($"SELECT cardinality(pg_blocking_pids({pid})) AS \"Value\"").SingleAsync(deadline.Token) > 0;
                if (blocked) break;
                await Task.Delay(25, deadline.Token);
            }
            Assert.True(blocked, "Staff operation did not serialize with session revocation.");
            await revocation.CommitAsync();
            assertDenied(await pending);
        }
        finally
        {
            if (!pending.IsCompleted)
            {
                await revocation.DisposeAsync();
                deadline.Cancel();
                try { await pending; } catch (OperationCanceledException) { }
            }
        }
    }
}
