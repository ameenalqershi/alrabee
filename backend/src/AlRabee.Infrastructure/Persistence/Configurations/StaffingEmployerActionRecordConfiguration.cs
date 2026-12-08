using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffingEmployerActionRecordConfiguration : IEntityTypeConfiguration<StaffingEmployerActionRecord>
{
    public void Configure(EntityTypeBuilder<StaffingEmployerActionRecord> b)
    {
        b.ToTable("StaffingEmployerActions", t =>
        {
            t.HasCheckConstraint("CK_StaffingEmployerActions_transition", "(\"FromStatus\" = 'NeedsInformation' AND \"ToStatus\" = 'Submitted') OR (\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved') AND \"ToStatus\" = 'CancellationRequested')");
            t.HasCheckConstraint("CK_StaffingEmployerActions_revision", "\"Revision\" > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FromStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.ToStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(4000).IsRequired();
        b.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffingRequestRecord>().WithMany().HasForeignKey(x => x.StaffingRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StaffingRequestId, x.Revision }).IsUnique();
    }
}
