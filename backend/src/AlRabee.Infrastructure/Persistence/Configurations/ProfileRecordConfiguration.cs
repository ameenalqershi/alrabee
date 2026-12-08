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

internal sealed class ProfileRecordConfiguration : IEntityTypeConfiguration<ProfileRecord>
{
    public void Configure(EntityTypeBuilder<ProfileRecord> builder)
    {
        builder.ToTable("Profiles", t => t.HasCheckConstraint("CK_Profiles_version", "\"Version\" > 0"));
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.Version).HasDefaultValue(1L).IsConcurrencyToken();
        builder.Property(x => x.DetailsJson).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Headline).HasMaxLength(160);
        builder.Property(x => x.Summary).HasMaxLength(4000);
        builder.Property(x => x.City).HasMaxLength(120);
        builder.HasOne<UserRecord>().WithOne().HasForeignKey<ProfileRecord>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
