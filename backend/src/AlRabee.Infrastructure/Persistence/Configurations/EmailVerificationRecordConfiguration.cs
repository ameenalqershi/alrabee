using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class EmailVerificationRecordConfiguration : IEntityTypeConfiguration<EmailVerificationRecord>
{
    public void Configure(EntityTypeBuilder<EmailVerificationRecord> builder)
    {
        builder.ToTable("EmailVerifications", t =>
        {
            t.HasCheckConstraint("CK_EmailVerifications_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_EmailVerifications_expiry", "\"ExpiresAt\" > \"IssuedAt\"");
            t.HasCheckConstraint("CK_EmailVerifications_consumed", "\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\")");
        });
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Digest).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.Digest).IsUnique();
        builder.HasOne<PublicAccountRecord>().WithOne().HasForeignKey<EmailVerificationRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
