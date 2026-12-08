using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class RefreshGrantRecordConfiguration : IEntityTypeConfiguration<RefreshGrantRecord>
{
    public void Configure(EntityTypeBuilder<RefreshGrantRecord> builder)
    {
        builder.ToTable("RefreshGrants", t =>
        {
            t.HasCheckConstraint("CK_RefreshGrants_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_RefreshGrants_dates", "\"ConsumedAt\" IS NULL OR \"ConsumedAt\" >= \"IssuedAt\"");
        });
        builder.HasKey(x => x.Digest);
        builder.Property(x => x.Digest).HasMaxLength(64).ValueGeneratedNever();
        builder.HasIndex(x => x.SessionId).IsUnique().HasFilter("\"ConsumedAt\" IS NULL");
        builder.HasOne<PublicSessionRecord>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict);
    }
}
