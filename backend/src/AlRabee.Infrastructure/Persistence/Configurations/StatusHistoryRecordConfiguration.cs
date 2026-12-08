using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Audit;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StatusHistoryRecordConfiguration : IEntityTypeConfiguration<StatusHistoryRecord>
{
    public void Configure(EntityTypeBuilder<StatusHistoryRecord> builder)
    {
        builder.ToTable("StatusHistory", table =>
        {
            table.HasCheckConstraint("CK_StatusHistory_revision", "\"Revision\" IS NULL OR \"Revision\" >= 0");
            table.HasCheckConstraint("CK_StatusHistory_status", "\"ToStatus\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn') AND (\"FromStatus\" IS NULL OR \"FromStatus\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn'))");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.HasIndex(x => new { x.ApplicationId, x.Revision }).IsUnique().HasFilter("\"Revision\" IS NOT NULL");
        builder.Property(x => x.FromStatus).HasMaxLength(24);
        builder.Property(x => x.ToStatus).HasMaxLength(24).IsRequired();
        builder.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ApplicationId, x.OccurredAt });
    }
}
