using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class PublicAccountRecordConfiguration : IEntityTypeConfiguration<PublicAccountRecord>
{
    public void Configure(EntityTypeBuilder<PublicAccountRecord> builder)
    {
        builder.ToTable("PublicAccounts", t =>
        {
            t.HasCheckConstraint("CK_PublicAccounts_erasure", "\"Erased\" = FALSE OR \"Suspended\" = TRUE");
            t.HasCheckConstraint("CK_PublicAccounts_moderation", "\"ModerationRevision\" >= 0");
            t.HasCheckConstraint("CK_PublicAccounts_kind", "\"Kind\" IN ('Candidate','Employer')");
            t.HasCheckConstraint("CK_PublicAccounts_phone", "\"PhoneNumber\" IS NULL OR \"PhoneNumber\" ~ '^[+]?[0-9]{7,15}$'");
            t.HasCheckConstraint("CK_PublicAccounts_email", "length(btrim(\"Email\")) > 0");
        });
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Email).HasMaxLength(254).IsRequired();
        builder.Property(x => x.PhoneNumber).HasMaxLength(16);
        builder.Property(x => x.ModerationRevision).IsConcurrencyToken();
        builder.Property(x => x.Kind).HasMaxLength(24).IsRequired();
        builder.HasOne<UserRecord>().WithOne().HasForeignKey<PublicAccountRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
