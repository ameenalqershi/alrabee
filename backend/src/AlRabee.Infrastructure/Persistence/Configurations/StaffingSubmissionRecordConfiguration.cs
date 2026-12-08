using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffingSubmissionRecordConfiguration : IEntityTypeConfiguration<StaffingSubmissionRecord>
{
    public void Configure(EntityTypeBuilder<StaffingSubmissionRecord> b)
    {
        b.ToTable("StaffingSubmissions", t => t.HasCheckConstraint("CK_StaffingSubmissions_fingerprint", "\"Fingerprint\" ~ '^[0-9A-F]{64}$'"));
        b.HasKey(x => new { x.ActorUserId, x.OrganizationId, x.Key });
        b.Property(x => x.Key).HasMaxLength(128);
        b.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffingRequestRecord>().WithMany().HasForeignKey(x => new { x.StaffingRequestId, x.OrganizationId })
            .HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
    }
}
