using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace AlRabee.PersistenceTests;

internal static class RuntimeGrantScenarios
{
    public static async Task VerifyAsync(AlRabeeDbContext db, Guid user, Xunit.Abstractions.ITestOutputHelper output)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "infra/production/runtime-grants.sql"))) root = root.Parent;
        Assert.NotNull(root);
        var sql = await File.ReadAllTextAsync(Path.Combine(root.FullName, "infra/production/runtime-grants.sql"));
        await using var tx = await db.Database.BeginTransactionAsync();
        // Isolated disposable database, transactional role creation; rollback removes role and grants.
        await db.Database.ExecuteSqlRawAsync("CREATE ROLE alrabee_runtime NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS");
        await db.Database.ExecuteSqlRawAsync(sql);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL ROLE alrabee_runtime");
        Assert.Equal(25, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM public.\"__EFMigrationsHistory\"").SingleAsync());
        Assert.Equal(38, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM information_schema.tables WHERE table_schema='recruitment' AND table_type='BASE TABLE'").SingleAsync());
        Assert.Single(await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\"={user} FOR UPDATE").AsNoTracking().ToListAsync());
        Assert.Equal(1, await db.Users.Where(u => u.Id == user).ExecuteUpdateAsync(s => s.SetProperty(u => u.DisplayName, "Synthetic runtime grant test")));
        db.AuditEvents.Add(new() { Id = Guid.NewGuid(), ActorUserId = user, Action = "Synthetic.RuntimeGrant", OccurredAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        async Task Denied(string statement)
        {
            await tx.CreateSavepointAsync("deny");
            var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(statement));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
            await tx.RollbackToSavepointAsync("deny");
            await tx.ReleaseSavepointAsync("deny");
        }
        await Denied("UPDATE recruitment.\"AuditEvents\" SET \"Action\"='tamper'");
        await Denied("DELETE FROM recruitment.\"AuditEvents\"");
        await Denied("TRUNCATE recruitment.\"AuditEvents\"");
        await Denied("ALTER TABLE recruitment.\"AuditEvents\" DISABLE TRIGGER audit_events_append_only");
        await Denied("DELETE FROM recruitment.\"ApplicationCvSnapshots\"");
        await Denied("UPDATE recruitment.\"JobHistory\" SET \"Action\"='tamper'");
        await Denied("DELETE FROM public.\"__EFMigrationsHistory\"");
        await Denied("CREATE TABLE recruitment.runtime_forbidden(id integer)");
        await Denied("CREATE TABLE public.runtime_forbidden(id integer)");
        await tx.RollbackAsync();
        db.ChangeTracker.Clear();
        output.WriteLine("QA06_GRANTS allowed read/lock/update/audit insert; 9 forbidden operations rejected by PostgreSQL privilege enforcement; all 38 tables classified.");
    }
}
