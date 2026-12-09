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
            t.HasCheckConstraint("CK_EmailVerifications_mail", "(\"PendingMail\" IS NULL AND \"MailNextAttemptAt\" IS NULL AND \"MailAttempts\" = 0) OR (\"PendingMail\" IS NOT NULL AND \"MailNextAttemptAt\" IS NOT NULL AND \"MailAttempts\" BETWEEN 0 AND 100 AND \"ConsumedAt\" IS NULL)");
        });
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Digest).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.Digest).IsUnique();
        builder.Property(x => x.PendingMail).HasMaxLength(1024);
        builder.HasIndex(x => new { x.MailNextAttemptAt, x.UserId }).HasFilter("\"PendingMail\" IS NOT NULL");
        builder.HasOne<PublicAccountRecord>().WithOne().HasForeignKey<EmailVerificationRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
