using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationCvSnapshotConfiguration : IEntityTypeConfiguration<ApplicationCvSnapshotRecord>
{
    public void Configure(EntityTypeBuilder<ApplicationCvSnapshotRecord> b)
    {
        b.ToTable("ApplicationCvSnapshots", t =>
        {
            t.HasCheckConstraint("CK_ApplicationCvSnapshots_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_ApplicationCvSnapshots_size", "\"SizeBytes\" BETWEEN 1 AND 5242880");
            t.HasCheckConstraint("CK_ApplicationCvSnapshots_consent", "length(btrim(\"ConsentVersion\")) > 0");
        });
        b.HasKey(x => x.ApplicationId);
        b.Property(x => x.ApplicationId).ValueGeneratedNever();
        b.Property(x => x.Digest).HasMaxLength(64).IsRequired();
        b.Property(x => x.OriginalName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ConsentVersion).HasMaxLength(40).IsRequired();
        b.HasOne<ApplicationRecord>().WithOne().HasForeignKey<ApplicationCvSnapshotRecord>(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}
internal sealed class ApplicationOutboxConfiguration : IEntityTypeConfiguration<ApplicationOutboxRecord>
{
    public void Configure(EntityTypeBuilder<ApplicationOutboxRecord> b)
    {
        b.ToTable("ApplicationOutbox", t =>
        {
            t.HasCheckConstraint("CK_ApplicationOutbox_event", "\"EventType\" IN ('Application.Submitted','Application.Review','Application.Interview','Application.Accepted','Application.Rejected','Application.Withdrawn')");
            t.HasCheckConstraint("CK_ApplicationOutbox_attempts", "\"Attempts\" BETWEEN 0 AND 5 AND (\"FailedAt\" IS NULL OR (\"Attempts\" = 5 AND \"ProcessedAt\" IS NULL))");
            t.HasCheckConstraint("CK_ApplicationOutbox_dates", "\"ProcessedAt\" IS NULL OR \"ProcessedAt\" >= \"OccurredAt\"");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        b.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ApplicationId, x.EventType }).IsUnique();
        b.HasIndex(x => new { x.OccurredAt, x.Id }).HasFilter("\"ProcessedAt\" IS NULL");
        b.HasIndex(x => new { x.NextAttemptAt, x.OccurredAt, x.Id }).HasFilter("\"ProcessedAt\" IS NULL AND \"FailedAt\" IS NULL");
    }
}
