using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class PublicSessionRecordConfiguration : IEntityTypeConfiguration<PublicSessionRecord>
{
    public void Configure(EntityTypeBuilder<PublicSessionRecord> builder)
    {
        builder.ToTable("PublicSessions", t =>
        {
            t.HasCheckConstraint("CK_PublicSessions_digest", "\"AccessDigest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_PublicSessions_dates", "\"ExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" <= \"ExpiresAt\"");
            t.HasCheckConstraint("CK_PublicSessions_revoked", "\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\"");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AccessDigest).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.AccessDigest).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.ExpiresAt });
        builder.HasOne<PublicAccountRecord>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
