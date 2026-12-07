using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffingDecisionRecordConfiguration : IEntityTypeConfiguration<StaffingDecisionRecord>
{
    public void Configure(EntityTypeBuilder<StaffingDecisionRecord> builder)
    {
        builder.ToTable("StaffingDecisions", table =>
        {
            table.HasCheckConstraint("CK_StaffingDecisions_status", "\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled') AND \"ToStatus\" IN ('UnderReview','NeedsInformation','Approved','Rejected','Cancelled') AND \"FromStatus\" <> \"ToStatus\"");
            table.HasCheckConstraint("CK_StaffingDecisions_reason", "length(btrim(\"Reason\")) > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.FromStatus).HasMaxLength(24).IsRequired();
        builder.Property(x => x.ToStatus).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(4000).IsRequired();
        builder.HasOne<StaffingRequestRecord>().WithMany().HasForeignKey(x => x.StaffingRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.AdminUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.StaffingRequestId, x.OccurredAt });
    }
}
