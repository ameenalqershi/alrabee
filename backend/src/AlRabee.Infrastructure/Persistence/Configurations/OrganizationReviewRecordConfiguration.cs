using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class OrganizationReviewRecordConfiguration : IEntityTypeConfiguration<OrganizationReviewRecord>
{
    public void Configure(EntityTypeBuilder<OrganizationReviewRecord> b)
    {
        b.ToTable("OrganizationReviews", t => t.HasCheckConstraint("CK_OrganizationReviews_transition",
            "(\"FromStatus\" = 'Pending' AND \"ToStatus\" IN ('Verified','Suspended')) OR (\"FromStatus\" = 'Verified' AND \"ToStatus\" IN ('Pending','Suspended')) OR (\"FromStatus\" = 'Suspended' AND \"ToStatus\" = 'Pending')"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FromStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.ToStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasOne<OrganizationRecord>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.OccurredAt });
    }
}
