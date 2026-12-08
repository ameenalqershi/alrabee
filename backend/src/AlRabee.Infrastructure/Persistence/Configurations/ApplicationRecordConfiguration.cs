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

internal sealed class ApplicationRecordConfiguration : IEntityTypeConfiguration<ApplicationRecord>
{
    public void Configure(EntityTypeBuilder<ApplicationRecord> builder)
    {
        builder.ToTable("Applications", table =>
        {
            table.HasCheckConstraint("CK_Applications_status", "\"Status\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn')");
            table.HasCheckConstraint("CK_Applications_revision", "\"Revision\" >= 0");
            table.HasCheckConstraint("CK_Applications_dates", "\"UpdatedAt\" >= \"CreatedAt\"");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Revision).IsConcurrencyToken();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.Property(x => x.CoverLetter).HasMaxLength(8000);
        builder.HasOne<JobRecord>().WithMany().HasForeignKey(x => new { x.JobId, x.OrganizationId }).HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.CandidateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentRecord>().WithMany().HasForeignKey(x => new { x.DocumentId, x.CandidateId }).HasPrincipalKey(x => new { x.Id, x.UserId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CandidateId, x.JobId }).IsUnique();
        builder.HasIndex(x => new { x.CandidateId, x.CreatedAt, x.Id }).IsDescending(false, true, true);
        builder.HasIndex(x => new { x.JobId, x.CreatedAt, x.Id }).IsDescending(false, true, true);
        builder.HasIndex(x => new { x.JobId, x.Status, x.CreatedAt, x.Id }).IsDescending(false, false, true, true);
        builder.HasIndex(x => new { x.OrganizationId, x.Status, x.CreatedAt });
    }
}
