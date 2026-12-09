using AlRabee.Infrastructure.Persistence.Records.Privacy;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class ErasureRequestConfiguration : IEntityTypeConfiguration<ErasureRequestRecord>
{
    public void Configure(EntityTypeBuilder<ErasureRequestRecord> b)
    {
        b.ToTable("ErasureRequests", t =>
        {
            t.HasCheckConstraint("CK_Erasure_status", "\"Status\" IN ('Pending','RestrictedErasure','Rejected')");
            t.HasCheckConstraint("CK_Erasure_revision", "\"Revision\" >= 0");
            t.HasCheckConstraint("CK_Erasure_decision", "(\"Status\" = 'Pending' AND \"DecidedBy\" IS NULL AND \"Reason\" IS NULL AND \"DecidedAt\" IS NULL) OR (\"Status\" <> 'Pending' AND \"DecidedBy\" IS NOT NULL AND length(btrim(\"Reason\")) > 0 AND \"DecidedAt\" IS NOT NULL)");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Status).HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(2000);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<PublicAccountRecord>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffAccountRecord>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.UserId).IsUnique().HasFilter("\"Status\" = 'Pending'");
        b.HasIndex(x => new { x.Status, x.CreatedAt, x.Id });
    }
}
