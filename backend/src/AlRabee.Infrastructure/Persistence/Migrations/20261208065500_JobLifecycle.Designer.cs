// Derived from the preceding provider snapshot; BE-06 changes applied manually pending EF verification.
using System;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AlRabeeDbContext))]
    [Migration("20261208065500_JobLifecycle")]
    partial class JobLifecycle
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasDefaultSchema("recruitment")
                .HasAnnotation("ProductVersion", "10.0.14")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Applications.ApplicationRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<Guid>("CandidateId")
                        .HasColumnType("uuid");

                    b.Property<string>("CoverLetter")
                        .HasMaxLength(8000)
                        .HasColumnType("character varying(8000)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("DocumentId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("JobId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Id");

                    b.HasIndex("CandidateId", "JobId")
                        .IsUnique();

                    b.HasIndex("DocumentId", "CandidateId");

                    b.HasIndex("JobId", "OrganizationId");

                    b.HasIndex("OrganizationId", "Status", "CreatedAt");

                    b.ToTable("Applications", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Applications_dates", "\"UpdatedAt\" >= \"CreatedAt\"");

                            t.HasCheckConstraint("CK_Applications_status", "\"Status\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Applications.StatusHistoryRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ApplicationId")
                        .HasColumnType("uuid");

                    b.Property<string>("FromStatus")
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("Id");

                    b.HasIndex("ActorUserId");

                    b.HasIndex("ApplicationId", "OccurredAt");

                    b.ToTable("StatusHistory", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StatusHistory_status", "\"ToStatus\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn') AND (\"FromStatus\" IS NULL OR \"FromStatus\" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn'))");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Audit.AuditEventRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("Action")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)");

                    b.Property<Guid?>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<Guid?>("TargetId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("ActorUserId");

                    b.HasIndex("OrganizationId", "OccurredAt");

                    b.ToTable("AuditEvents", "recruitment");
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("ContentType")
                        .IsRequired()
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("OriginalName")
                        .IsRequired()
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)");

                    b.Property<long>("SizeBytes")
                        .HasColumnType("bigint");

                    b.Property<string>("StorageKey")
                        .IsRequired()
                        .HasMaxLength(512)
                        .HasColumnType("character varying(512)");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("StorageKey")
                        .IsUnique();

                    b.HasIndex("UserId");

                    b.ToTable("Documents", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Documents_size", "\"SizeBytes\" > 0");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentSecurityRecord", b =>
                {
                    b.Property<Guid>("DocumentId")
                        .HasColumnType("uuid");

                    b.Property<string>("Digest")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset?>("ScannedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("DocumentId");

                    b.ToTable("DocumentSecurity", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_DocumentSecurity_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");

                            t.HasCheckConstraint("CK_DocumentSecurity_scan", "\"Status\" NOT IN ('Clean','Rejected') OR \"ScannedAt\" IS NOT NULL");

                            t.HasCheckConstraint("CK_DocumentSecurity_status", "\"Status\" IN ('Quarantined','Clean','Rejected','Deleted')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.ProfileRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<string>("City")
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("DetailsJson")
                        .IsRequired()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("jsonb")
                        .HasDefaultValueSql("'{}'::jsonb");

                    b.Property<string>("Headline")
                        .HasMaxLength(160)
                        .HasColumnType("character varying(160)");

                    b.Property<string>("Summary")
                        .HasMaxLength(4000)
                        .HasColumnType("character varying(4000)");

                    b.Property<long>("Version")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bigint")
                        .HasDefaultValue(1L);

                    b.HasKey("UserId");

                    b.ToTable("Profiles", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Profiles_version", "\"Version\" > 0");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.CredentialThrottleRecord", b =>
                {
                    b.Property<string>("Scope")
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<string>("Bucket")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset>("WindowStart")
                        .HasColumnType("timestamp with time zone");

                    b.Property<int>("Count")
                        .HasColumnType("integer");

                    b.HasKey("Scope", "Bucket", "WindowStart");

                    b.HasIndex("WindowStart");

                    b.ToTable("CredentialThrottles", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_CredentialThrottles_count", "\"Count\" BETWEEN 1 AND 120");

                            t.HasCheckConstraint("CK_CredentialThrottles_scope", "\"Scope\" IN ('registration','sessions')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.EmailVerificationRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset?>("ConsumedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Digest")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset>("IssuedAt")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("UserId");

                    b.HasIndex("Digest")
                        .IsUnique();

                    b.ToTable("EmailVerifications", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_EmailVerifications_consumed", "\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\")");

                            t.HasCheckConstraint("CK_EmailVerifications_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");

                            t.HasCheckConstraint("CK_EmailVerifications_expiry", "\"ExpiresAt\" > \"IssuedAt\"");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PasswordRecoveryRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset?>("ConsumedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Digest")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset>("IssuedAt")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("UserId");

                    b.HasIndex("Digest")
                        .IsUnique();

                    b.ToTable("PasswordRecoveries", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_PasswordRecoveries_dates", "\"ExpiresAt\" > \"IssuedAt\" AND (\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\"))");

                            t.HasCheckConstraint("CK_PasswordRecoveries_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<string>("Email")
                        .IsRequired()
                        .HasMaxLength(254)
                        .HasColumnType("character varying(254)");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("UserId");

                    b.ToTable("PublicAccounts", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_PublicAccounts_email", "length(btrim(\"Email\")) > 0");

                            t.HasCheckConstraint("CK_PublicAccounts_kind", "\"Kind\" IN ('Candidate','Employer')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PublicSessionRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("AccessDigest")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset>("AccessExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset?>("RevokedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("AccessDigest")
                        .IsUnique();

                    b.HasIndex("UserId", "ExpiresAt");

                    b.ToTable("PublicSessions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_PublicSessions_dates", "\"ExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" <= \"ExpiresAt\"");

                            t.HasCheckConstraint("CK_PublicSessions_digest", "\"AccessDigest\" ~ '^[0-9A-F]{64}$'");

                            t.HasCheckConstraint("CK_PublicSessions_revoked", "\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\"");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.RefreshGrantRecord", b =>
                {
                    b.Property<string>("Digest")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset?>("ConsumedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset>("IssuedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("SessionId")
                        .HasColumnType("uuid");

                    b.HasKey("Digest");

                    b.HasIndex("SessionId")
                        .IsUnique()
                        .HasFilter("\"ConsumedAt\" IS NULL");

                    b.ToTable("RefreshGrants", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_RefreshGrants_dates", "\"ConsumedAt\" IS NULL OR \"ConsumedAt\" >= \"IssuedAt\"");

                            t.HasCheckConstraint("CK_RefreshGrants_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffAccountRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<bool>("Enabled")
                        .HasColumnType("boolean");

                    b.Property<long?>("LastTotpStep")
                        .HasColumnType("bigint");

                    b.Property<string>("PasswordHash")
                        .IsRequired()
                        .HasMaxLength(1024)
                        .HasColumnType("character varying(1024)");

                    b.Property<string>("ProtectedTotpSeed")
                        .IsRequired()
                        .HasMaxLength(2048)
                        .HasColumnType("character varying(2048)");

                    b.HasKey("UserId");

                    b.ToTable("StaffAccounts", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffAccounts_step", "\"LastTotpStep\" IS NULL OR \"LastTotpStep\" >= 0");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffPermissionRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<int>("Permission")
                        .HasColumnType("integer");

                    b.HasKey("UserId", "Permission");

                    b.ToTable("StaffPermissions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffPermissions_permission", "\"Permission\" BETWEEN 1 AND 14");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffSessionRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Digest")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<DateTimeOffset>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset?>("RevokedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("Digest")
                        .IsUnique();

                    b.HasIndex("UserId", "ExpiresAt");

                    b.ToTable("StaffSessions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffSessions_dates", "\"ExpiresAt\" > \"CreatedAt\" AND (\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\")");

                            t.HasCheckConstraint("CK_StaffSessions_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("DisplayName")
                        .IsRequired()
                        .HasMaxLength(160)
                        .HasColumnType("character varying(160)");

                    b.Property<bool>("EmailConfirmed")
                        .HasColumnType("boolean");

                    b.Property<string>("NormalizedEmail")
                        .IsRequired()
                        .HasMaxLength(320)
                        .HasColumnType("character varying(320)");

                    b.Property<string>("PasswordHash")
                        .HasMaxLength(1024)
                        .HasColumnType("character varying(1024)");

                    b.HasKey("Id");

                    b.HasIndex("NormalizedEmail")
                        .IsUnique();

                    b.ToTable("Users", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Users_email", "length(btrim(\"NormalizedEmail\")) > 0 AND \"NormalizedEmail\" = upper(\"NormalizedEmail\")");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.JobHistoryRecord", b =>
                {
                    b.Property<Guid>("JobId")
                        .HasColumnType("uuid");

                    b.Property<long>("Revision")
                        .HasColumnType("bigint");

                    b.Property<string>("Action")
                        .IsRequired()
                        .HasMaxLength(40)
                        .HasColumnType("character varying(40)");

                    b.Property<Guid>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<string>("FromStatus")
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(1000)
                        .HasColumnType("character varying(1000)");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("JobId", "Revision");

                    b.HasIndex("ActorUserId");

                    b.ToTable("JobHistory", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_JobHistory_reason", "length(btrim(\"Reason\")) > 0");

                            t.HasCheckConstraint("CK_JobHistory_revision", "\"Revision\" >= 0");

                            t.HasCheckConstraint("CK_JobHistory_status", "(\"FromStatus\" IS NULL OR \"FromStatus\" IN ('Draft','Pending','Published','Closed','Rejected')) AND \"ToStatus\" IN ('Draft','Pending','Published','Closed','Rejected')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.JobRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("City")
                        .IsRequired()
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("CreatedByAdminId")
                        .HasColumnType("uuid");

                    b.Property<string>("Description")
                        .IsRequired()
                        .HasMaxLength(16000)
                        .HasColumnType("character varying(16000)");

                    b.Property<string>("EmploymentType")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset?>("ExpiresAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset?>("PublishedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid?>("PublishedByAdminId")
                        .HasColumnType("uuid");

                    b.Property<long>("Revision")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bigint")
                        .HasDefaultValue(0L);

                    b.Property<Guid?>("StaffingRequestId")
                        .HasColumnType("uuid");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)");

                    b.HasKey("Id");

                    b.HasIndex("CreatedByAdminId");

                    b.HasIndex("PublishedByAdminId");

                    b.HasIndex("OrganizationId", "Status");

                    b.HasIndex("StaffingRequestId", "OrganizationId");

                    b.HasIndex("Status", "PublishedAt");

                    b.ToTable("Jobs", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Jobs_central_origin", "(\"StaffingRequestId\" IS NULL AND \"CreatedByAdminId\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"StaffingRequestId\" IS NOT NULL AND \"CreatedByAdminId\" IS NOT NULL AND ((\"PublishedAt\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"PublishedAt\" IS NOT NULL AND \"PublishedByAdminId\" IS NOT NULL)))");

                            t.HasCheckConstraint("CK_Jobs_dates", "(\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"CreatedAt\") AND (\"PublishedAt\" IS NULL OR \"PublishedAt\" >= \"CreatedAt\")");

                            t.HasCheckConstraint("CK_Jobs_published", "\"Status\" <> 'Published' OR \"PublishedAt\" IS NOT NULL");

                            t.HasCheckConstraint("CK_Jobs_revision", "\"Revision\" >= 0");

                            t.HasCheckConstraint("CK_Jobs_status", "\"Status\" IN ('Draft','Pending','Published','Closed','Rejected')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.SavedJobRecord", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("JobId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("UserId", "JobId");

                    b.HasIndex("JobId");

                    b.ToTable("SavedJobs", "recruitment");
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Notifications.NotificationRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("Body")
                        .IsRequired()
                        .HasMaxLength(4000)
                        .HasColumnType("character varying(4000)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<DateTimeOffset?>("ReadAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Type")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.HasKey("Id");

                    b.HasIndex("UserId", "ReadAt", "CreatedAt");

                    b.ToTable("Notifications", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Notifications_read", "\"ReadAt\" IS NULL OR \"ReadAt\" >= \"CreatedAt\"");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Organizations.MembershipRecord", b =>
                {
                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Role")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("OrganizationId", "UserId");

                    b.HasIndex("UserId");

                    b.ToTable("Memberships", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Memberships_role", "\"Role\" IN ('Owner','Recruiter')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("City")
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)");

                    b.Property<string>("ContactEmail")
                        .HasMaxLength(254)
                        .HasColumnType("character varying(254)");

                    b.Property<string>("ContactPhone")
                        .HasMaxLength(16)
                        .HasColumnType("character varying(16)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<long>("Version")
                        .IsConcurrencyToken()
                        .ValueGeneratedOnAdd()
                        .HasColumnType("bigint")
                        .HasDefaultValue(1L);

                    b.Property<string>("Website")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)");

                    b.HasKey("Id");

                    b.HasIndex("Status");

                    b.ToTable("Organizations", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_Organizations_status", "\"Status\" IN ('Pending','Verified','Suspended')");

                            t.HasCheckConstraint("CK_Organizations_version", "\"Version\" > 0");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationReviewRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<string>("FromStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(1000)
                        .HasColumnType("character varying(1000)");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("Id");

                    b.HasIndex("ActorUserId");

                    b.HasIndex("OrganizationId", "OccurredAt");

                    b.ToTable("OrganizationReviews", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_OrganizationReviews_transition", "(\"FromStatus\" = 'Pending' AND \"ToStatus\" IN ('Verified','Suspended')) OR (\"FromStatus\" = 'Verified' AND \"ToStatus\" IN ('Pending','Suspended')) OR (\"FromStatus\" = 'Suspended' AND \"ToStatus\" = 'Pending')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingDecisionRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<Guid>("AdminUserId")
                        .HasColumnType("uuid");

                    b.Property<string>("FromStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(4000)
                        .HasColumnType("character varying(4000)");

                    b.Property<Guid>("StaffingRequestId")
                        .HasColumnType("uuid");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("Id");

                    b.HasIndex("AdminUserId");

                    b.HasIndex("StaffingRequestId", "OccurredAt");

                    b.ToTable("StaffingDecisions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffingDecisions_reason", "length(btrim(\"Reason\")) > 0");

                            t.HasCheckConstraint("CK_StaffingDecisions_status", "\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled') AND \"ToStatus\" IN ('UnderReview','NeedsInformation','Approved','Rejected','Cancelled') AND \"FromStatus\" <> \"ToStatus\"");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingEmployerActionRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<Guid>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<string>("FromStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<DateTimeOffset>("OccurredAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("Reason")
                        .IsRequired()
                        .HasMaxLength(4000)
                        .HasColumnType("character varying(4000)");

                    b.Property<long>("Revision")
                        .HasColumnType("bigint");

                    b.Property<Guid>("StaffingRequestId")
                        .HasColumnType("uuid");

                    b.Property<string>("ToStatus")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.HasKey("Id");

                    b.HasIndex("ActorUserId");

                    b.HasIndex("StaffingRequestId", "Revision")
                        .IsUnique();

                    b.ToTable("StaffingEmployerActions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffingEmployerActions_revision", "\"Revision\" > 0");

                            t.HasCheckConstraint("CK_StaffingEmployerActions_transition", "(\"FromStatus\" = 'NeedsInformation' AND \"ToStatus\" = 'Submitted') OR (\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved') AND \"ToStatus\" = 'CancellationRequested')");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid");

                    b.Property<string>("City")
                        .IsRequired()
                        .HasMaxLength(120)
                        .HasColumnType("character varying(120)");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.Property<string>("EmploymentType")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<int>("Headcount")
                        .HasColumnType("integer");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<string>("Requirements")
                        .IsRequired()
                        .HasMaxLength(16000)
                        .HasColumnType("character varying(16000)");

                    b.Property<long>("Revision")
                        .IsConcurrencyToken()
                        .HasColumnType("bigint");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(24)
                        .HasColumnType("character varying(24)");

                    b.Property<Guid>("SubmittedByUserId")
                        .HasColumnType("uuid");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone");

                    b.HasKey("Id");

                    b.HasIndex("SubmittedByUserId");

                    b.HasIndex("OrganizationId", "CreatedAt");

                    b.HasIndex("Status", "CreatedAt");

                    b.ToTable("StaffingRequests", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffingRequests_dates", "\"UpdatedAt\" >= \"CreatedAt\"");

                            t.HasCheckConstraint("CK_StaffingRequests_headcount", "\"Headcount\" > 0");

                            t.HasCheckConstraint("CK_StaffingRequests_revision", "\"Revision\" >= 0");

                            t.HasCheckConstraint("CK_StaffingRequests_status", "\"Status\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled')");

                            t.HasCheckConstraint("CK_StaffingRequests_title", "length(btrim(\"Title\")) > 0");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingSubmissionRecord", b =>
                {
                    b.Property<Guid>("ActorUserId")
                        .HasColumnType("uuid");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid");

                    b.Property<string>("Key")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)");

                    b.Property<string>("Fingerprint")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)");

                    b.Property<Guid>("StaffingRequestId")
                        .HasColumnType("uuid");

                    b.HasKey("ActorUserId", "OrganizationId", "Key");

                    b.HasIndex("StaffingRequestId", "OrganizationId");

                    b.ToTable("StaffingSubmissions", "recruitment", t =>
                        {
                            t.HasCheckConstraint("CK_StaffingSubmissions_fingerprint", "\"Fingerprint\" ~ '^[0-9A-F]{64}$'");
                        });
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Applications.ApplicationRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("CandidateId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentRecord", null)
                        .WithMany()
                        .HasForeignKey("DocumentId", "CandidateId")
                        .HasPrincipalKey("Id", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Jobs.JobRecord", null)
                        .WithMany()
                        .HasForeignKey("JobId", "OrganizationId")
                        .HasPrincipalKey("Id", "OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Applications.StatusHistoryRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Applications.ApplicationRecord", null)
                        .WithMany()
                        .HasForeignKey("ApplicationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Audit.AuditEventRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict);
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentSecurityRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Candidates.DocumentSecurityRecord", "DocumentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Candidates.ProfileRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Candidates.ProfileRecord", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.EmailVerificationRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Identity.EmailVerificationRecord", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PasswordRecoveryRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Identity.PasswordRecoveryRecord", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.PublicSessionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.PublicAccountRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.RefreshGrantRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.PublicSessionRecord", null)
                        .WithMany()
                        .HasForeignKey("SessionId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffAccountRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithOne()
                        .HasForeignKey("AlRabee.Infrastructure.Persistence.Records.Identity.StaffAccountRecord", "UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffPermissionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.StaffAccountRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Identity.StaffSessionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.StaffAccountRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.JobHistoryRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Jobs.JobRecord", null)
                        .WithMany()
                        .HasForeignKey("JobId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.JobRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("CreatedByAdminId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("PublishedByAdminId")
                        .OnDelete(DeleteBehavior.Restrict);

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", null)
                        .WithMany()
                        .HasForeignKey("StaffingRequestId", "OrganizationId")
                        .HasPrincipalKey("Id", "OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict);
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Jobs.SavedJobRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Jobs.JobRecord", null)
                        .WithMany()
                        .HasForeignKey("JobId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Notifications.NotificationRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Organizations.MembershipRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationReviewRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingDecisionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("AdminUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", null)
                        .WithMany()
                        .HasForeignKey("StaffingRequestId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingEmployerActionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", null)
                        .WithMany()
                        .HasForeignKey("StaffingRequestId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Organizations.OrganizationRecord", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("SubmittedByUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });

            modelBuilder.Entity("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingSubmissionRecord", b =>
                {
                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Identity.UserRecord", null)
                        .WithMany()
                        .HasForeignKey("ActorUserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();

                    b.HasOne("AlRabee.Infrastructure.Persistence.Records.Staffing.StaffingRequestRecord", null)
                        .WithMany()
                        .HasForeignKey("StaffingRequestId", "OrganizationId")
                        .HasPrincipalKey("Id", "OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired();
                });
#pragma warning restore 612, 618
        }
    }
}
