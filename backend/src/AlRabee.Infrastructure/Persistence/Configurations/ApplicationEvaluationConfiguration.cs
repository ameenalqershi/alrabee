using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationEvaluationConfiguration : IEntityTypeConfiguration<ApplicationEvaluationRecord>
{
    public void Configure(EntityTypeBuilder<ApplicationEvaluationRecord> b)
    {
        b.ToTable("ApplicationEvaluations", t =>
        {
            t.HasCheckConstraint("CK_ApplicationEvaluations_revision", "\"ApplicationRevision\" >= 0");
            t.HasCheckConstraint("CK_ApplicationEvaluations_note", "length(btrim(\"Note\")) > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Note).HasMaxLength(2000).IsRequired();
        b.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffAccountRecord>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ApplicationId, x.CreatedAt, x.Id });
    }
}
