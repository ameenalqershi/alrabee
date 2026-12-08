using Microsoft.EntityFrameworkCore;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Candidates;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using AlRabee.Infrastructure.Persistence.Records.Notifications;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Configurations;

namespace AlRabee.Infrastructure.Persistence;

public sealed class AlRabeeDbContext(DbContextOptions<AlRabeeDbContext> options) : DbContext(options)
{
    public DbSet<UserRecord> Users => Set<UserRecord>();
    public DbSet<ProfileRecord> Profiles => Set<ProfileRecord>();
    public DbSet<OrganizationRecord> Organizations => Set<OrganizationRecord>();
    public DbSet<MembershipRecord> Memberships => Set<MembershipRecord>();
    public DbSet<JobRecord> Jobs => Set<JobRecord>();
    public DbSet<DocumentRecord> Documents => Set<DocumentRecord>();
    public DbSet<ApplicationRecord> Applications => Set<ApplicationRecord>();
    public DbSet<StatusHistoryRecord> StatusHistory => Set<StatusHistoryRecord>();
    public DbSet<SavedJobRecord> SavedJobs => Set<SavedJobRecord>();
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();
    public DbSet<AuditEventRecord> AuditEvents => Set<AuditEventRecord>();

    public DbSet<StaffingRequestRecord> StaffingRequests => Set<StaffingRequestRecord>();
    public DbSet<StaffingDecisionRecord> StaffingDecisions => Set<StaffingDecisionRecord>();

    public DbSet<PublicAccountRecord> PublicAccounts => Set<PublicAccountRecord>();
    public DbSet<EmailVerificationRecord> EmailVerifications => Set<EmailVerificationRecord>();

    public DbSet<PublicSessionRecord> PublicSessions => Set<PublicSessionRecord>();
    public DbSet<RefreshGrantRecord> RefreshGrants => Set<RefreshGrantRecord>();

    public DbSet<PasswordRecoveryRecord> PasswordRecoveries => Set<PasswordRecoveryRecord>();

    public DbSet<CredentialThrottleRecord> CredentialThrottles => Set<CredentialThrottleRecord>();

    public DbSet<StaffAccountRecord> StaffAccounts => Set<StaffAccountRecord>();
    public DbSet<StaffPermissionRecord> StaffPermissions => Set<StaffPermissionRecord>();
    public DbSet<StaffSessionRecord> StaffSessions => Set<StaffSessionRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("recruitment");
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfiguration(new UserRecordConfiguration());
        modelBuilder.ApplyConfiguration(new PublicAccountRecordConfiguration());
        modelBuilder.ApplyConfiguration(new EmailVerificationRecordConfiguration());
        modelBuilder.ApplyConfiguration(new PublicSessionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshGrantRecordConfiguration());
        modelBuilder.ApplyConfiguration(new PasswordRecoveryRecordConfiguration());
        modelBuilder.ApplyConfiguration(new CredentialThrottleRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffAccountRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffPermissionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffSessionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new ProfileRecordConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationRecordConfiguration());
        modelBuilder.ApplyConfiguration(new OrganizationReviewRecordConfiguration());
        modelBuilder.ApplyConfiguration(new MembershipRecordConfiguration());
        modelBuilder.ApplyConfiguration(new JobRecordConfiguration());
        modelBuilder.ApplyConfiguration(new JobHistoryRecordConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentRecordConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentSecurityRecordConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationRecordConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationEvaluationConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationCvSnapshotConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationOutboxConfiguration());
        modelBuilder.ApplyConfiguration(new StatusHistoryRecordConfiguration());
        modelBuilder.ApplyConfiguration(new SavedJobRecordConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationRecordConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new JobReportConfiguration());
        modelBuilder.ApplyConfiguration(new ModerationDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new ErasureRequestConfiguration());
        modelBuilder.ApplyConfiguration(new WorkerLeaseConfiguration());
        modelBuilder.ApplyConfiguration(new StaffingMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InterviewConfiguration());
        modelBuilder.ApplyConfiguration(new InterviewHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new AuditEventRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffingRequestRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffingDecisionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffingSubmissionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new StaffingEmployerActionRecordConfiguration());
    }
}
