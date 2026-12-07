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

internal sealed class UserRecordConfiguration : IEntityTypeConfiguration<UserRecord>
{
    public void Configure(EntityTypeBuilder<UserRecord> builder)
    {
        builder.ToTable("Users", table =>
        {
            table.HasCheckConstraint("CK_Users_email", "length(btrim(\"NormalizedEmail\")) > 0 AND \"NormalizedEmail\" = upper(\"NormalizedEmail\")");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(1024);
        builder.HasIndex(x => x.NormalizedEmail).IsUnique();
    }
}
