using AlRabee.Infrastructure.Persistence.Records.Coordination;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffingMessageConfiguration : IEntityTypeConfiguration<StaffingMessageRecord>
{
    public void Configure(EntityTypeBuilder<StaffingMessageRecord> b)
    {
        b.ToTable("StaffingMessages", t =>
        {
            t.HasCheckConstraint("CK_StaffingMessages_role", "\"SenderRole\" IN ('Employer','Staff')");
            t.HasCheckConstraint("CK_StaffingMessages_body", "length(btrim(\"Body\"))>0");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.SenderRole).HasMaxLength(16); b.Property(x => x.Body).HasMaxLength(2000);
        b.HasOne<StaffingRequestRecord>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RequestId, x.Id }); b.HasIndex(x => new { x.SenderRole, x.Id }); b.HasIndex(x => new { x.ActorId, x.CreatedAt });
    }
}
internal sealed class InterviewConfiguration : IEntityTypeConfiguration<InterviewRecord>
{
    public void Configure(EntityTypeBuilder<InterviewRecord> b)
    {
        b.ToTable("Interviews", t =>
        {
            t.HasCheckConstraint("CK_Interviews_state", "\"Status\" IN ('Invited','Confirmed','Declined','Cancelled','Completed')");
            t.HasCheckConstraint("CK_Interviews_duration", "\"DurationMinutes\" BETWEEN 15 AND 180");
            t.HasCheckConstraint("CK_Interviews_mode", "\"Mode\" IN ('InPerson','Remote')");
            t.HasCheckConstraint("CK_Interviews_revision", "\"Revision\">=0");
            t.HasCheckConstraint("CK_Interviews_dates", "\"StartsAt\">\"CreatedAt\"");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TimeZone).HasMaxLength(100); b.Property(x => x.Mode).HasMaxLength(16); b.Property(x => x.Status).HasMaxLength(16);
        b.Property(x => x.Instructions).HasMaxLength(1000); b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffAccountRecord>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.ApplicationId).IsUnique().HasFilter("\"Status\" IN ('Invited','Confirmed')");
        b.HasIndex(x => new { x.Status, x.Id }); b.HasIndex(x => x.StartsAt);
    }
}
internal sealed class InterviewHistoryConfiguration : IEntityTypeConfiguration<InterviewHistoryRecord>
{
    public void Configure(EntityTypeBuilder<InterviewHistoryRecord> b)
    {
        b.ToTable("InterviewHistory", t =>
        {
            t.HasCheckConstraint("CK_InterviewHistory_role", "\"ActorRole\" IN ('Staff','Candidate')");
            t.HasCheckConstraint("CK_InterviewHistory_state", "\"Status\" IN ('Invited','Confirmed','Declined','Cancelled','Completed')");
            t.HasCheckConstraint("CK_InterviewHistory_revision", "\"Revision\">=0");
        });
        b.HasKey(x => new { x.InterviewId, x.Revision });
        b.Property(x => x.ActorRole).HasMaxLength(16); b.Property(x => x.Status).HasMaxLength(16);
        b.HasOne<InterviewRecord>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
    }
}
