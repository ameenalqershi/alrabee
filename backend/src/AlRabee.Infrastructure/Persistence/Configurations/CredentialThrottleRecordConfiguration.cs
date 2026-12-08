using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class CredentialThrottleRecordConfiguration : IEntityTypeConfiguration<CredentialThrottleRecord>
{
    public void Configure(EntityTypeBuilder<CredentialThrottleRecord> builder)
    {
        builder.ToTable("CredentialThrottles", t =>
        {
            t.HasCheckConstraint("CK_CredentialThrottles_count", "\"Count\" BETWEEN 1 AND 120");
            t.HasCheckConstraint("CK_CredentialThrottles_scope", "\"Scope\" IN ('registration','sessions')");
        });
        builder.HasKey(x => new { x.Scope, x.Bucket, x.WindowStart });
        builder.Property(x => x.Scope).HasMaxLength(24);
        builder.Property(x => x.Bucket).HasMaxLength(64);
        builder.HasIndex(x => x.WindowStart);
    }
}
