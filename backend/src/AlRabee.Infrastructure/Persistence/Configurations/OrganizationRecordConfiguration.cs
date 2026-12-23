using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Audit;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class OrganizationRecordConfiguration : IEntityTypeConfiguration<OrganizationRecord>
{
    public void Configure(EntityTypeBuilder<OrganizationRecord> builder)
    {
        builder.ToTable("Organizations", table =>
        {
            table.HasCheckConstraint("CK_Organizations_version", "\"Version\" > 0");
            table.HasCheckConstraint("CK_Organizations_status", "\"Status\" IN ('Pending','Verified','Suspended')");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken();
        builder.Property(x => x.ContactEmail).HasMaxLength(254);
        builder.Property(x => x.ContactPhone).HasMaxLength(16);
        builder.Property(x => x.City).HasMaxLength(120);
        builder.Property(x => x.Website).HasMaxLength(500);
        builder.Property(x => x.Sector).HasMaxLength(80);
        builder.Property(x => x.Summary).HasMaxLength(600);
        builder.Property(x => x.PublicListing).HasDefaultValue(false);
        builder.HasIndex(x => new { x.Status, x.PublicListing, x.Name });
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.HasIndex(x => x.Status);
    }
}
