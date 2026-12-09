using AlRabee.Infrastructure.Persistence.Records.Moderation;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class JobReportConfiguration : IEntityTypeConfiguration<JobReportRecord>
{
    public void Configure(EntityTypeBuilder<JobReportRecord> b)
    {
        b.ToTable("JobReports", t =>
        {
            t.HasCheckConstraint("CK_JobReports_category", "\"Category\" IN ('Misleading','Fraud','Inappropriate','Other')");
            t.HasCheckConstraint("CK_JobReports_status", "\"Status\" IN ('Submitted','Review','Resolved','Dismissed')");
            t.HasCheckConstraint("CK_JobReports_revision", "\"Revision\" >= 0");
            t.HasCheckConstraint("CK_JobReports_description", "length(btrim(\"Description\")) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Category).HasMaxLength(24);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Status).HasMaxLength(24);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<JobRecord>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PublicAccountRecord>().WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ReporterId, x.CreatedAt });
        b.HasIndex(x => new { x.Status, x.Id });
        b.HasIndex(x => new { x.ReporterId, x.JobId }).IsUnique().HasFilter("\"Status\" IN ('Submitted','Review')");
    }
}
internal sealed class ModerationDecisionConfiguration : IEntityTypeConfiguration<ModerationDecisionRecord>
{
    public void Configure(EntityTypeBuilder<ModerationDecisionRecord> b)
    {
        b.ToTable("ModerationDecisions", t =>
        {
            t.HasCheckConstraint("CK_ModerationDecisions_target", "(\"ReportId\" IS NULL) <> (\"AccountUserId\" IS NULL)");
            t.HasCheckConstraint("CK_ModerationDecisions_revision", "\"Revision\" > 0");
            t.HasCheckConstraint("CK_ModerationDecisions_reason", "length(btrim(\"Reason\")) > 0");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Action).HasMaxLength(32);
        b.Property(x => x.Reason).HasMaxLength(2000);
        b.HasOne<JobReportRecord>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PublicAccountRecord>().WithMany().HasForeignKey(x => x.AccountUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffAccountRecord>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ReportId, x.Revision }).IsUnique();
        b.HasIndex(x => new { x.AccountUserId, x.Revision }).IsUnique();
    }
}
