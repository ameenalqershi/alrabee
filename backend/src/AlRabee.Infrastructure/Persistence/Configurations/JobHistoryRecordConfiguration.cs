using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class JobHistoryRecordConfiguration : IEntityTypeConfiguration<JobHistoryRecord>
{
    public void Configure(EntityTypeBuilder<JobHistoryRecord> b)
    {
        b.ToTable("JobHistory", t =>
        {
            t.HasCheckConstraint("CK_JobHistory_actor", "(\"ActorUserId\" IS NULL) = (\"Action\" = 'Expire')");
            t.HasCheckConstraint("CK_JobHistory_revision", "\"Revision\" >= 0");
            t.HasCheckConstraint("CK_JobHistory_reason", "length(btrim(\"Reason\")) > 0");
            t.HasCheckConstraint("CK_JobHistory_status", "(\"FromStatus\" IS NULL OR \"FromStatus\" IN ('Draft','Pending','Published','Closed','Rejected')) AND \"ToStatus\" IN ('Draft','Pending','Published','Closed','Rejected')");
        });
        b.HasKey(x => new { x.JobId, x.Revision });
        b.Property(x => x.Action).HasMaxLength(40).IsRequired();
        b.Property(x => x.FromStatus).HasMaxLength(24);
        b.Property(x => x.ToStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasOne<JobRecord>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
