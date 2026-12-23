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
using Testcontainers.PostgreSql;
using System.Security.Cryptography;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Audit;

namespace AlRabee.PersistenceTests;

public sealed class SchemaTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public async Task Migration_roundtrip_and_relational_constraints()
    {
        // Each invocation uses a disposable database. Never use production credentials.
        var containerMode = Environment.GetEnvironmentVariable("ALRABEE_TESTCONTAINERS");
        var connection = Environment.GetEnvironmentVariable("ALRABEE_SCHEMA_TEST_CONNECTION");
        if (containerMode is not (null or "1"))
            throw new InvalidOperationException("ALRABEE_TESTCONTAINERS must be unset or 1.");
        if (containerMode == "1" && connection is not null)
            throw new InvalidOperationException("Do not combine Testcontainers with an external database connection.");
        if (containerMode == "1" && Environment.GetEnvironmentVariable("ALRABEE_SYNTHETIC_BACKUP_DRILL") is not null)
            throw new InvalidOperationException("The separate Docker backup drill owns its database.");
        await using var container = containerMode == "1"
            ? new PostgreSqlBuilder("postgres:17")
                .WithDatabase("alrabee_test")
                .WithUsername("postgres")
                .WithPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))
                .WithEnvironment("POSTGRES_INITDB_ARGS", "--locale=C.UTF-8 --encoding=UTF8")
                .WithCleanUp(true)
                .Build()
            : null;
        if (container is not null)
        {
            using var startTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await container.StartAsync(startTimeout.Token);
            connection = container.GetConnectionString();
        }
        var options = new DbContextOptionsBuilder<AlRabeeDbContext>().UseNpgsql(connection ??
            throw new InvalidOperationException("Run the dedicated isolated PostgreSQL CI workflow.")).Options;
        await using var db = new AlRabeeDbContext(options);
        var migrator = db.GetService<IMigrator>();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await VerifyUpgradePreservesLegacyJob(db, migrator);
        Assert.Equal(27, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Contains("20261209194945_PublicAccountContact", await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(38, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM information_schema.tables WHERE table_schema = 'recruitment' AND table_type = 'BASE TABLE'").SingleAsync());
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
                Id = Guid.NewGuid(),
                CandidateId = candidate,
                JobId = job,
                OrganizationId = organization,
                DocumentId = document,
                Status = "Submitted",
                CreatedAt = now,
                UpdatedAt = now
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
            var application = await db.Applications.AsNoTracking().SingleAsync();
            db.Profiles.Add(new ProfileRecord { UserId = candidate, Headline = "مهندس", City = "Aden", CreatedAt = now });
            db.Memberships.Add(new MembershipRecord { OrganizationId = company, UserId = other, Role = "Owner", CreatedAt = now });
            db.SavedJobs.Add(new SavedJobRecord { UserId = candidate, JobId = job, CreatedAt = now });
            db.Notifications.Add(new NotificationRecord { Id = Guid.NewGuid(), UserId = candidate, Type = "Application", Body = "Synthetic", CreatedAt = now });
            db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), ActorUserId = other, OrganizationId = company, Action = "Synthetic", TargetId = application.Id, OccurredAt = now });
            db.StatusHistory.Add(new StatusHistoryRecord { Id = Guid.NewGuid(), ApplicationId = application.Id, ActorUserId = candidate, ToStatus = "Submitted", OccurredAt = now });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            Assert.Equal("مهندس", (await db.Profiles.SingleAsync()).Headline);
            Assert.Equal("Owner", (await db.Memberships.SingleAsync()).Role);
            Assert.Equal(job, (await db.SavedJobs.SingleAsync()).JobId);
            Assert.Equal(candidate, (await db.Notifications.SingleAsync()).UserId);
            Assert.Equal(application.Id, (await db.AuditEvents.SingleAsync()).TargetId);
            await RuntimeGrantScenarios.VerifyAsync(db, candidate, output);
            Assert.Equal("Submitted", (await db.StatusHistory.SingleAsync()).ToStatus);
            db.ChangeTracker.Clear();

            db.Profiles.Add(new ProfileRecord { UserId = candidate, CreatedAt = now });
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            db.Profiles.Add(new ProfileRecord { UserId = Guid.NewGuid(), CreatedAt = now });
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            db.Memberships.Add(new MembershipRecord { OrganizationId = company, UserId = other, Role = "Owner", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            db.Memberships.Add(new MembershipRecord { OrganizationId = company2, UserId = other, Role = "Admin", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.SavedJobs.Add(new SavedJobRecord { UserId = candidate, JobId = job, CreatedAt = now });
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            db.SavedJobs.Add(new SavedJobRecord { UserId = candidate, JobId = Guid.NewGuid(), CreatedAt = now });
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            db.Notifications.Add(new NotificationRecord { Id = Guid.NewGuid(), UserId = candidate, Type = "Test", Body = "Synthetic", CreatedAt = now, ReadAt = now.AddMinutes(-1) });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), ActorUserId = Guid.NewGuid(), Action = "Test", OccurredAt = now });
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            db.StatusHistory.Add(new StatusHistoryRecord { Id = Guid.NewGuid(), ApplicationId = application.Id, ActorUserId = candidate, ToStatus = "Invalid", OccurredAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.Organizations.Add(new OrganizationRecord { Id = Guid.NewGuid(), Name = "Invalid", Status = "Invalid", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.Jobs.Add(new JobRecord { Id = Guid.NewGuid(), OrganizationId = company, Title = "Invalid", Description = "Synthetic", City = "Aden", EmploymentType = "FullTime", Status = "Published", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.Jobs.Add(new JobRecord { Id = Guid.NewGuid(), OrganizationId = company, Title = "Invalid", Description = "Synthetic", City = "Aden", EmploymentType = "FullTime", Status = "Draft", CreatedAt = now, ExpiresAt = now.AddDays(-1) });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.Users.Add(new UserRecord { Id = Guid.NewGuid(), NormalizedEmail = "lower@example.invalid", DisplayName = "Invalid", CreatedAt = now });
            await Reject(db, PostgresErrorCodes.CheckViolation);
            db.Documents.Add(new DocumentRecord { Id = Guid.NewGuid(), UserId = candidate, StorageKey = "test-a", OriginalName = "dup.pdf", ContentType = "application/pdf", SizeBytes = 100, CreatedAt = now });
            await Reject(db, PostgresErrorCodes.UniqueViolation);
            var savedDocument = await db.Documents.SingleAsync(x => x.Id == doc);
            db.Documents.Remove(savedDocument);
            await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
            Assert.Equal(1, await db.Applications.CountAsync());
            Assert.Equal(2, await db.Documents.CountAsync());
            Assert.Equal(1, await db.StatusHistory.CountAsync());
            await VerifyCentralStaffing(db, options, candidate, other, company, company2, now);
            await AuthorizationScenarios.VerifyAsync(options, candidate, other, company, company2, application.Id, doc);
            await ProtectedKeyRestoreScenarios.VerifyAsync(options, output);
            await CertificateTransitionScenarios.VerifyAsync(options, output);
            await IdentityMailScenarios.VerifyAsync(options);
            await RegistrationScenarios.VerifyAsync(options);
            await SessionScenarios.VerifyAsync(options);
            await RecoveryScenarios.VerifyAsync(options);
            await CredentialThrottleScenarios.VerifyAsync(options);
            await StaffIdentityScenarios.VerifyAsync(options);
            await CandidateProfileScenarios.VerifyAsync(options);
            await CandidateCvScenarios.VerifyAsync(options);
            await OrganizationScenarios.VerifyAsync(options);
            await DirectoryScenarios.VerifyAsync(options);
            await StaffingLifecycleScenarios.VerifyAsync(options);
            await PublicJobSearchScenarios.VerifyAsync(options, candidate, other, output);
            await HttpRecruitmentScenarios.VerifyAsync(connection!, options, output);
        }
        finally
        {
            db.ChangeTracker.Clear();
            // Disposable synthetic fixtures only: remove notification state before testing structural downgrade.
            await db.Notifications.Where(n => n.SourceEventId != null).ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Notifications.NotificationPreferenceRecord>().ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Applications.ApplicationOutboxRecord>().ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.InterviewHistoryRecord>().ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.InterviewRecord>().ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Coordination.StaffingMessageRecord>().ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Jobs.JobHistoryRecord>().Where(h => h.ActorUserId == null).ExecuteDeleteAsync();
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Privacy.ErasureRequestRecord>().ExecuteDeleteAsync();
            await db.PublicAccounts.Where(a => a.Erased).ExecuteUpdateAsync(s => s.SetProperty(a => a.Erased, false));
            await db.Set<AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentSecurityRecord>().ExecuteUpdateAsync(s => s.SetProperty(a => a.BytesErasedAt, (DateTimeOffset?)null));
            await migrator.MigrateAsync(Migration.InitialDatabase);
        }
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        Assert.False(await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('recruitment.\"Users\"') IS NOT NULL AS \"Value\"").SingleAsync());
        await migrator.MigrateAsync();
        Assert.Equal(27, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.StaffingRequests.CountAsync());
        if (Environment.GetEnvironmentVariable("ALRABEE_SYNTHETIC_BACKUP_DRILL") == "1")
        {
            // Fresh disposable database and one synthetic marker; no user data or credentials.
            var marker = Guid.Parse("7b16cf14-3b01-4da4-8201-4b00f82d1910");
            db.Users.Add(new UserRecord { Id = marker, NormalizedEmail = "BACKUP-DRILL@EXAMPLE.INVALID", DisplayName = "Synthetic backup marker", CreatedAt = DateTimeOffset.UtcNow });
            var document = Guid.Parse("4fb4166b-98d5-43c1-9787-27c1aed5d779");
            var bytes = "%PDF-1.7 synthetic backup marker"u8.ToArray();
            db.Documents.Add(new DocumentRecord { Id = document, UserId = marker, StorageKey = AlRabee.Infrastructure.Candidates.CvStorage.Key(document), OriginalName = "synthetic.pdf", ContentType = "application/pdf", SizeBytes = bytes.Length, CreatedAt = DateTimeOffset.UtcNow });
            db.Set<DocumentSecurityRecord>().Add(new DocumentSecurityRecord { DocumentId = document, Digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), Status = "Clean", ScannedAt = DateTimeOffset.UtcNow });
            db.AuditEvents.Add(new AuditEventRecord { Id = Guid.Parse("bfba1920-42f7-42a4-8c49-72a9e9954c0a"), ActorUserId = marker, Action = "Synthetic.Backup", TargetId = marker, OccurredAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        else await migrator.MigrateAsync(Migration.InitialDatabase);
        if (container is not null)
            output.WriteLine("QA02_TESTCONTAINERS passed: actual PostgreSQL 17 container, full migration and relational regression suite.");
    }

    private static async Task VerifyUpgradePreservesLegacyJob(AlRabeeDbContext db, IMigrator migrator)
    {
        var initial = db.Database.GetMigrations().First();
        await migrator.MigrateAsync(initial);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO recruitment."Organizations" ("Id", "Name", "Status", "CreatedAt")
            VALUES ('11111111-1111-4111-8111-111111111111', 'Legacy synthetic', 'Verified', '2026-01-01T00:00:00Z');
            INSERT INTO recruitment."Jobs" ("Id", "OrganizationId", "Title", "Description", "City", "EmploymentType", "Status", "CreatedAt", "PublishedAt")
            VALUES ('22222222-2222-4222-8222-222222222222', '11111111-1111-4111-8111-111111111111', 'Legacy job', 'Synthetic', 'Aden', 'FullTime', 'Published', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z');
            """);
        await migrator.MigrateAsync();
        var legacy = await db.Jobs.AsNoTracking().SingleAsync();
        Assert.Equal("Legacy job", legacy.Title);
        Assert.Null(legacy.WorkMode);
        Assert.Null(legacy.StaffingRequestId);
        Assert.Null(legacy.CreatedByAdminId);
        Assert.Null(legacy.PublishedByAdminId);
        await migrator.MigrateAsync(initial);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM recruitment.\"Jobs\"").SingleAsync());
        Assert.False(await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('recruitment.\"StaffingRequests\"') IS NOT NULL AS \"Value\"").SingleAsync());
        await migrator.MigrateAsync();
        Assert.Equal("Legacy job", (await db.Jobs.AsNoTracking().SingleAsync()).Title);
        await db.Jobs.ExecuteDeleteAsync();
        await db.Organizations.ExecuteDeleteAsync();
    }

    private static async Task VerifyCentralStaffing(AlRabeeDbContext db, DbContextOptions<AlRabeeDbContext> options,
        Guid candidate, Guid admin, Guid company, Guid otherCompany, DateTimeOffset now)
    {
        StaffingRequestRecord Request(Guid organization, int headcount = 2, string status = "Submitted", string title = "مهندس") => new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization,
            SubmittedByUserId = candidate,
            Title = title,
            Headcount = headcount,
            City = "Aden",
            EmploymentType = "FullTime",
            Requirements = "Synthetic",
            Status = status,
            CreatedAt = now,
            UpdatedAt = now
        };
        var request = Request(company);
        db.StaffingRequests.Add(request);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal("مهندس", (await db.StaffingRequests.AsNoTracking().SingleAsync()).Title);
        db.StaffingRequests.Add(Request(company, headcount: 0));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.StaffingRequests.Add(Request(company, status: "Published"));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.StaffingRequests.Add(Request(company, title: " "));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.StaffingRequests.Add(Request(Guid.NewGuid()));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);

        var invalidDate = Request(company);
        invalidDate.UpdatedAt = now.AddMinutes(-1);
        db.StaffingRequests.Add(invalidDate);
        await Reject(db, PostgresErrorCodes.CheckViolation);
        var invalidRevision = Request(company);
        invalidRevision.Revision = -1;
        db.StaffingRequests.Add(invalidRevision);
        await Reject(db, PostgresErrorCodes.CheckViolation);
        var invalidActor = Request(company);
        invalidActor.SubmittedByUserId = Guid.NewGuid();
        db.StaffingRequests.Add(invalidActor);
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);

        await using (var first = new AlRabeeDbContext(options))
        await using (var second = new AlRabeeDbContext(options))
        {
            var a = await first.StaffingRequests.SingleAsync(x => x.Id == request.Id);
            var b = await second.StaffingRequests.SingleAsync(x => x.Id == request.Id);
            a.Status = "Approved";
            a.Revision++;
            first.StaffingDecisions.Add(new StaffingDecisionRecord
            {
                Id = Guid.NewGuid(),
                StaffingRequestId = request.Id,
                AdminUserId = admin,
                FromStatus = "Submitted",
                ToStatus = "Approved",
                Reason = "Synthetic approval",
                OccurredAt = now
            });
            await first.SaveChangesAsync();
            b.Status = "Rejected";
            b.Revision++;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        }
        Assert.Equal("Approved", (await db.StaffingRequests.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, await db.StaffingDecisions.CountAsync());
        StaffingDecisionRecord Decision(Guid actor, string reason, string to = "Cancelled") => new()
        {
            Id = Guid.NewGuid(),
            StaffingRequestId = request.Id,
            AdminUserId = actor,
            FromStatus = "Approved",
            ToStatus = to,
            Reason = reason,
            OccurredAt = now
        };
        db.StaffingDecisions.Add(Decision(admin, " "));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.StaffingDecisions.Add(Decision(admin, "Invalid status", "Published"));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.StaffingDecisions.Add(Decision(Guid.NewGuid(), "Unknown actor"));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);

        JobRecord Job(Guid organization, Guid? creator, Guid? publisher) => new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization,
            StaffingRequestId = request.Id,
            CreatedByAdminId = creator,
            PublishedByAdminId = publisher,
            Title = "Centralized job",
            Description = "Synthetic",
            City = "Aden",
            EmploymentType = "FullTime",
            Status = "Published",
            CreatedAt = now,
            PublishedAt = now
        };
        db.Jobs.Add(Job(otherCompany, admin, admin));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
        db.Jobs.Add(Job(company, null, admin));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.Jobs.Add(Job(company, admin, null));
        await Reject(db, PostgresErrorCodes.CheckViolation);
        db.Jobs.Add(Job(company, Guid.NewGuid(), admin));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
        db.Jobs.Add(Job(company, admin, Guid.NewGuid()));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
        db.Jobs.Add(Job(company, admin, admin));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var linked = await db.Jobs.AsNoTracking().SingleAsync(x => x.StaffingRequestId == request.Id);
        Assert.Equal(admin, linked.PublishedByAdminId);
        db.StaffingRequests.Remove(await db.StaffingRequests.SingleAsync(x => x.Id == request.Id));
        await Reject(db, PostgresErrorCodes.ForeignKeyViolation);
    }

    private static async Task Reject(AlRabeeDbContext db, string sqlState)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        db.ChangeTracker.Clear();
    }
}
