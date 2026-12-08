using Microsoft.EntityFrameworkCore;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Audit;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class JobRecordConfiguration : IEntityTypeConfiguration<JobRecord>
{
    public void Configure(EntityTypeBuilder<JobRecord> builder)
    {
        builder.ToTable("Jobs", table =>
        {
            table.HasCheckConstraint("CK_Jobs_revision", "\"Revision\" >= 0");
            table.HasCheckConstraint("CK_Jobs_status", "\"Status\" IN ('Draft','Pending','Published','Closed','Rejected')");
            table.HasCheckConstraint("CK_Jobs_dates", "(\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"CreatedAt\") AND (\"PublishedAt\" IS NULL OR \"PublishedAt\" >= \"CreatedAt\")");
            table.HasCheckConstraint("CK_Jobs_published", "\"Status\" <> 'Published' OR \"PublishedAt\" IS NOT NULL");
            table.HasCheckConstraint("CK_Jobs_central_origin", "(\"StaffingRequestId\" IS NULL AND \"CreatedByAdminId\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"StaffingRequestId\" IS NOT NULL AND \"CreatedByAdminId\" IS NOT NULL AND ((\"PublishedAt\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"PublishedAt\" IS NOT NULL AND \"PublishedByAdminId\" IS NOT NULL)))");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Revision).HasDefaultValue(0L).IsConcurrencyToken();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(16000).IsRequired();
        builder.Property(x => x.City).HasMaxLength(120).IsRequired();
        builder.Property(x => x.EmploymentType).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.HasOne<OrganizationRecord>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasAlternateKey(x => new { x.Id, x.OrganizationId });
        builder.HasOne<StaffingRequestRecord>().WithMany()
            .HasForeignKey(x => new { x.StaffingRequestId, x.OrganizationId })
            .HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.CreatedByAdminId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.PublishedByAdminId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.Status, x.PublishedAt });
        builder.HasIndex(x => new { x.OrganizationId, x.Status });
    }
}
