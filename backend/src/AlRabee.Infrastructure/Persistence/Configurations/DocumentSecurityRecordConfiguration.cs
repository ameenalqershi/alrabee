using AlRabee.Infrastructure.Persistence.Records.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class DocumentSecurityRecordConfiguration : IEntityTypeConfiguration<DocumentSecurityRecord>
{
    public void Configure(EntityTypeBuilder<DocumentSecurityRecord> b)
    {
        b.ToTable("DocumentSecurity", t =>
        {
            t.HasCheckConstraint("CK_DocumentSecurity_erased", "\"BytesErasedAt\" IS NULL OR \"Status\" = 'Deleted'");
            t.HasCheckConstraint("CK_DocumentSecurity_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_DocumentSecurity_status", "\"Status\" IN ('Quarantined','Clean','Rejected','Deleted')");
            t.HasCheckConstraint("CK_DocumentSecurity_scan", "\"Status\" NOT IN ('Clean','Rejected') OR \"ScannedAt\" IS NOT NULL");
        });
        b.HasKey(x => x.DocumentId);
        b.HasIndex(x => new { x.Status, x.BytesErasedAt, x.DocumentId });
        b.Property(x => x.DocumentId).ValueGeneratedNever();
        b.Property(x => x.Digest).HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.HasOne<DocumentRecord>().WithOne().HasForeignKey<DocumentSecurityRecord>(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}
