using AlRabee.Infrastructure.Persistence.Records.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class WorkerLeaseConfiguration : IEntityTypeConfiguration<WorkerLeaseRecord>
{
    public void Configure(EntityTypeBuilder<WorkerLeaseRecord> b)
    {
        b.ToTable("WorkerLeases", t =>
        {
            t.HasCheckConstraint("CK_WorkerLeases_token", "(\"Token\" IS NULL) = (\"LeaseUntil\" IS NULL)");
            t.HasCheckConstraint("CK_WorkerLeases_failures", "\"ConsecutiveFailures\" BETWEEN 0 AND 10");
        });
        b.HasKey(x => x.Name); b.Property(x => x.Name).HasMaxLength(40);
    }
}
