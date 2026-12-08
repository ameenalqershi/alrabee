using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffPermissionRecordConfiguration : IEntityTypeConfiguration<StaffPermissionRecord>
{
    public void Configure(EntityTypeBuilder<StaffPermissionRecord> b)
    {
        b.ToTable("StaffPermissions", t => t.HasCheckConstraint("CK_StaffPermissions_permission", "\"Permission\" BETWEEN 1 AND 14"));
        b.HasKey(x => new { x.UserId, x.Permission });
        b.HasOne<StaffAccountRecord>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
