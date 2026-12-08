using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class PasswordRecoveryRecordConfiguration : IEntityTypeConfiguration<PasswordRecoveryRecord>
{
    public void Configure(EntityTypeBuilder<PasswordRecoveryRecord> builder)
    {
        builder.ToTable("PasswordRecoveries", t =>
        {
            t.HasCheckConstraint("CK_PasswordRecoveries_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
            t.HasCheckConstraint("CK_PasswordRecoveries_dates", "\"ExpiresAt\" > \"IssuedAt\" AND (\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\"))");
        });
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Digest).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.Digest).IsUnique();
        builder.HasOne<PublicAccountRecord>().WithOne().HasForeignKey<PasswordRecoveryRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
