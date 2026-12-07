using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace AlRabee.PersistenceTests;

public sealed class SchemaTests
{
    private static string Connection => Environment.GetEnvironmentVariable("ALRABEE_SCHEMA_TEST_CONNECTION")
        ?? throw new InvalidOperationException("Run the dedicated isolated PostgreSQL CI workflow.");

    [Fact]
    public async Task Migration_roundtrip_and_relational_constraints()
    {
        // Each CI invocation uses a disposable database. Never use production credentials.
        var options = new DbContextOptionsBuilder<AlRabeeDbContext>().UseNpgsql(Connection).Options;
        await using var db = new AlRabeeDbContext(options);
        var migrator = db.GetService<IMigrator>();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await migrator.MigrateAsync();
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(11, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM information_schema.tables WHERE table_schema = 'recruitment' AND table_type = 'BASE TABLE'").SingleAsync());
        try
        {
            var now = DateTimeOffset.UtcNow;
            var candidate = Guid.NewGuid(); var other = Guid.NewGuid();
            var company = Guid.NewGuid(); var company2 = Guid.NewGuid();
            var job = Guid.NewGuid(); var doc = Guid.NewGuid(); var otherDoc = Guid.NewGuid();
            db.Users.AddRange(new UserRecord { Id = candidate, NormalizedEmail = "CANDIDATE@EXAMPLE.INVALID", DisplayName = "Synthetic", CreatedAt = now },
                new UserRecord { Id = other, NormalizedEmail = "OTHER@EXAMPLE.INVALID", DisplayName = "Synthetic 2", CreatedAt = now });
            db.Organizations.AddRange(new OrganizationRecord { Id = company, Name = "Synthetic Company", Status = "Verified", CreatedAt = now },
                new OrganizationRecord { Id = company2, Name = "Other Company", Status = "Verified", CreatedAt = now });
            await db.SaveChangesAsync();
            db.Jobs.Add(new JobRecord { Id = job, OrganizationId = company, Title = "Engineer", Description = "Synthetic", City = "Aden", EmploymentType = "FullTime", Status = "Published", CreatedAt = now, PublishedAt = now });
            db.Documents.AddRange(new DocumentRecord { Id = doc, UserId = candidate, StorageKey = "test-a", OriginalName = "a.pdf", ContentType = "application/pdf", SizeBytes = 100, CreatedAt = now },
                new DocumentRecord { Id = otherDoc, UserId = other, StorageKey = "test-b", OriginalName = "b.pdf", ContentType = "application/pdf", SizeBytes = 200, CreatedAt = now });
            await db.SaveChangesAsync();
            ApplicationRecord Create(Guid organization, Guid document) => new()
            {
                Id = Guid.NewGuid(), CandidateId = candidate, JobId = job, OrganizationId = organization,
                DocumentId = document, Status = "Submitted", CreatedAt = now, UpdatedAt = now
            };
            db.Applications.Add(Create(company2, doc));
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            db.Applications.Add(Create(company, otherDoc));
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            db.Applications.Add(Create(company, doc));
            await db.SaveChangesAsync();
            db.Applications.Add(Create(company, doc));
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            db.Users.Add(new UserRecord { Id = Guid.NewGuid(), NormalizedEmail = "CANDIDATE@EXAMPLE.INVALID", DisplayName = "Duplicate", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            db.Documents.Add(new DocumentRecord { Id = Guid.NewGuid(), UserId = candidate, StorageKey = "invalid-size", OriginalName = "x.pdf", ContentType = "application/pdf", SizeBytes = 0, CreatedAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            Assert.Equal(1, await db.Applications.CountAsync());
        }
        finally
        {
            db.ChangeTracker.Clear();
            await migrator.MigrateAsync(Migration.InitialDatabase);
        }
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        Assert.False(await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('recruitment.\"Users\"') IS NOT NULL AS \"Value\"").SingleAsync());
        await migrator.MigrateAsync();
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0, await db.Users.CountAsync());
        await migrator.MigrateAsync(Migration.InitialDatabase);
    }

    private static async Task Reject(AlRabeeDbContext db, string sqlState)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        db.ChangeTracker.Clear();
    }
}
