using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlRabee.Infrastructure.Persistence.Configurations;

internal sealed class StaffAccountRecordConfiguration : IEntityTypeConfiguration<StaffAccountRecord>
{
    public void Configure(EntityTypeBuilder<StaffAccountRecord> b)
    {
        b.ToTable("StaffAccounts", t => t.HasCheckConstraint("CK_StaffAccounts_step", "\"LastTotpStep\" IS NULL OR \"LastTotpStep\" >= 0"));
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.Property(x => x.PasswordHash).HasMaxLength(1024).IsRequired();
        b.Property(x => x.ProtectedTotpSeed).HasMaxLength(2048).IsRequired();
        b.HasOne<UserRecord>().WithOne().HasForeignKey<StaffAccountRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
