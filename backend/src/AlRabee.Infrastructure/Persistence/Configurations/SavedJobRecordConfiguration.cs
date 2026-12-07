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

internal sealed class SavedJobRecordConfiguration : IEntityTypeConfiguration<SavedJobRecord>
{
    public void Configure(EntityTypeBuilder<SavedJobRecord> builder)
    {
        builder.ToTable("SavedJobs");
        builder.HasKey(x => new { x.UserId, x.JobId });
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.JobId).ValueGeneratedNever();

        builder.HasOne<UserRecord>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JobRecord>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}
