using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffingRequestRecordConfiguration : IEntityTypeConfiguration<StaffingRequestRecord>
{
    public void Configure(EntityTypeBuilder<StaffingRequestRecord> builder)
    {
        builder.ToTable("StaffingRequests", table =>
        {
            table.HasCheckConstraint("CK_StaffingRequests_work_mode", """ "WorkMode" IS NULL OR "WorkMode" IN ('OnSite','Remote','Hybrid') """);
            table.HasCheckConstraint("CK_StaffingRequests_work_mode_city", """ "WorkMode" IS NULL OR "WorkMode" = 'Remote' OR length(btrim("City")) > 0 """);
            table.HasCheckConstraint("CK_StaffingRequests_headcount", "\"Headcount\" > 0");
            table.HasCheckConstraint("CK_StaffingRequests_status", "\"Status\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled')");
            table.HasCheckConstraint("CK_StaffingRequests_dates", "\"UpdatedAt\" >= \"CreatedAt\"");
            table.HasCheckConstraint("CK_StaffingRequests_revision", "\"Revision\" >= 0");
            table.HasCheckConstraint("CK_StaffingRequests_title", "length(btrim(\"Title\")) > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasAlternateKey(x => new { x.Id, x.OrganizationId });
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.City).HasMaxLength(120).IsRequired();
        builder.Property(x => x.WorkMode).HasMaxLength(24);
        builder.Property(x => x.EmploymentType).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Requirements).HasMaxLength(16000).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Revision).IsConcurrencyToken();
        builder.HasOne<OrganizationRecord>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
        builder.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}
