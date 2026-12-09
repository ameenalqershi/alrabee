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

internal sealed class AuditEventRecordConfiguration : IEntityTypeConfiguration<AuditEventRecord>
{
    public void Configure(EntityTypeBuilder<AuditEventRecord> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Action).HasMaxLength(128).IsRequired();
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrganizationRecord>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.OrganizationId, x.OccurredAt });
        builder.HasIndex(x => new { x.OccurredAt, x.Id }).IsDescending(true, true);
        builder.HasIndex(x => new { x.TargetId, x.OccurredAt, x.Id }).IsDescending(false, true, true);
        builder.HasIndex(x => new { x.Action, x.OccurredAt, x.Id }).IsDescending(false, true, true);
    }
}
