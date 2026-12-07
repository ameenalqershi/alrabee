using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AlRabee.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AlRabeeDbContext))]
[Migration("20261208000000_InitialRecruitment")]
public sealed class InitialRecruitment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE SCHEMA IF NOT EXISTS recruitment;
        CREATE TABLE recruitment."Users" (
         "Id" uuid PRIMARY KEY, "NormalizedEmail" varchar(320) NOT NULL UNIQUE, "DisplayName" varchar(160) NOT NULL,
         "PasswordHash" varchar(1024), "EmailConfirmed" boolean NOT NULL, "CreatedAt" timestamptz NOT NULL,
         CONSTRAINT "CK_Users_email" CHECK (length(btrim("NormalizedEmail")) > 0 AND "NormalizedEmail" = upper("NormalizedEmail"))
        );
        CREATE TABLE recruitment."Profiles" (
         "UserId" uuid PRIMARY KEY REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "Headline" varchar(160), "Summary" varchar(4000), "City" varchar(120), "CreatedAt" timestamptz NOT NULL
        );
        CREATE TABLE recruitment."Organizations" (
         "Id" uuid PRIMARY KEY, "Name" varchar(200) NOT NULL, "Status" varchar(24) NOT NULL, "CreatedAt" timestamptz NOT NULL,
         CONSTRAINT "CK_Organizations_status" CHECK ("Status" IN ('Pending','Verified','Suspended'))
        );
        CREATE INDEX "IX_Organizations_Status" ON recruitment."Organizations"("Status");
        CREATE TABLE recruitment."Memberships" (
         "OrganizationId" uuid NOT NULL REFERENCES recruitment."Organizations"("Id") ON DELETE RESTRICT,
         "UserId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "Role" varchar(24) NOT NULL, "CreatedAt" timestamptz NOT NULL, PRIMARY KEY("OrganizationId","UserId"),
         CONSTRAINT "CK_Memberships_role" CHECK ("Role" IN ('Owner','Recruiter'))
        );
        CREATE INDEX "IX_Memberships_UserId" ON recruitment."Memberships"("UserId");
        CREATE TABLE recruitment."Jobs" (
         "Id" uuid PRIMARY KEY, "OrganizationId" uuid NOT NULL REFERENCES recruitment."Organizations"("Id") ON DELETE RESTRICT,
         "Title" varchar(200) NOT NULL, "Description" varchar(16000) NOT NULL, "City" varchar(120) NOT NULL,
         "EmploymentType" varchar(24) NOT NULL, "Status" varchar(24) NOT NULL, "CreatedAt" timestamptz NOT NULL,
         "PublishedAt" timestamptz, "ExpiresAt" timestamptz, UNIQUE("Id","OrganizationId"),
         CONSTRAINT "CK_Jobs_status" CHECK ("Status" IN ('Draft','Pending','Published','Closed','Rejected')),
         CONSTRAINT "CK_Jobs_dates" CHECK (("ExpiresAt" IS NULL OR "ExpiresAt" > "CreatedAt") AND ("PublishedAt" IS NULL OR "PublishedAt" >= "CreatedAt")),
         CONSTRAINT "CK_Jobs_published" CHECK ("Status" <> 'Published' OR "PublishedAt" IS NOT NULL)
        );
        CREATE INDEX "IX_Jobs_Status_PublishedAt" ON recruitment."Jobs"("Status","PublishedAt");
        CREATE INDEX "IX_Jobs_OrganizationId_Status" ON recruitment."Jobs"("OrganizationId","Status");
        CREATE TABLE recruitment."Documents" (
         "Id" uuid PRIMARY KEY, "UserId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "StorageKey" varchar(512) NOT NULL UNIQUE, "OriginalName" varchar(255) NOT NULL, "ContentType" varchar(120) NOT NULL,
         "SizeBytes" bigint NOT NULL, "CreatedAt" timestamptz NOT NULL, UNIQUE("Id","UserId"),
         CONSTRAINT "CK_Documents_size" CHECK ("SizeBytes" > 0)
        );
        CREATE INDEX "IX_Documents_UserId" ON recruitment."Documents"("UserId");
        CREATE TABLE recruitment."Applications" (
         "Id" uuid PRIMARY KEY, "JobId" uuid NOT NULL, "OrganizationId" uuid NOT NULL,
         "CandidateId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT, "DocumentId" uuid NOT NULL,
         "Status" varchar(24) NOT NULL, "CoverLetter" varchar(8000), "CreatedAt" timestamptz NOT NULL, "UpdatedAt" timestamptz NOT NULL,
         UNIQUE("CandidateId","JobId"),
         FOREIGN KEY("JobId","OrganizationId") REFERENCES recruitment."Jobs"("Id","OrganizationId") ON DELETE RESTRICT,
         FOREIGN KEY("DocumentId","CandidateId") REFERENCES recruitment."Documents"("Id","UserId") ON DELETE RESTRICT,
         CONSTRAINT "CK_Applications_status" CHECK ("Status" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn')),
         CONSTRAINT "CK_Applications_dates" CHECK ("UpdatedAt" >= "CreatedAt")
        );
        CREATE INDEX "IX_Applications_JobId_OrganizationId" ON recruitment."Applications"("JobId","OrganizationId");
        CREATE INDEX "IX_Applications_DocumentId_CandidateId" ON recruitment."Applications"("DocumentId","CandidateId");
        CREATE INDEX "IX_Applications_OrganizationId_Status_CreatedAt" ON recruitment."Applications"("OrganizationId","Status","CreatedAt");
        CREATE TABLE recruitment."StatusHistory" (
         "Id" uuid PRIMARY KEY, "ApplicationId" uuid NOT NULL REFERENCES recruitment."Applications"("Id") ON DELETE RESTRICT,
         "ActorUserId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "FromStatus" varchar(24), "ToStatus" varchar(24) NOT NULL, "OccurredAt" timestamptz NOT NULL,
         CONSTRAINT "CK_StatusHistory_status" CHECK ("ToStatus" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn') AND ("FromStatus" IS NULL OR "FromStatus" IN ('Submitted','Review','Interview','Accepted','Rejected','Withdrawn')))
        );
        CREATE INDEX "IX_StatusHistory_ApplicationId_OccurredAt" ON recruitment."StatusHistory"("ApplicationId","OccurredAt");
        CREATE INDEX "IX_StatusHistory_ActorUserId" ON recruitment."StatusHistory"("ActorUserId");
        CREATE TABLE recruitment."SavedJobs" (
         "UserId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "JobId" uuid NOT NULL REFERENCES recruitment."Jobs"("Id") ON DELETE RESTRICT,
         "CreatedAt" timestamptz NOT NULL, PRIMARY KEY("UserId","JobId")
        );
        CREATE INDEX "IX_SavedJobs_JobId" ON recruitment."SavedJobs"("JobId");
        CREATE TABLE recruitment."Notifications" (
         "Id" uuid PRIMARY KEY, "UserId" uuid NOT NULL REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "Type" varchar(64) NOT NULL, "Body" varchar(4000) NOT NULL, "CreatedAt" timestamptz NOT NULL, "ReadAt" timestamptz,
         CONSTRAINT "CK_Notifications_read" CHECK ("ReadAt" IS NULL OR "ReadAt" >= "CreatedAt")
        );
        CREATE INDEX "IX_Notifications_UserId_ReadAt_CreatedAt" ON recruitment."Notifications"("UserId","ReadAt","CreatedAt");
        CREATE TABLE recruitment."AuditEvents" (
         "Id" uuid PRIMARY KEY, "ActorUserId" uuid REFERENCES recruitment."Users"("Id") ON DELETE RESTRICT,
         "OrganizationId" uuid REFERENCES recruitment."Organizations"("Id") ON DELETE RESTRICT,
         "Action" varchar(128) NOT NULL, "TargetId" uuid, "OccurredAt" timestamptz NOT NULL
        );
        CREATE INDEX "IX_AuditEvents_ActorUserId" ON recruitment."AuditEvents"("ActorUserId");
        CREATE INDEX "IX_AuditEvents_OrganizationId_OccurredAt" ON recruitment."AuditEvents"("OrganizationId","OccurredAt");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE recruitment."AuditEvents";
        DROP TABLE recruitment."Notifications";
        DROP TABLE recruitment."SavedJobs";
        DROP TABLE recruitment."StatusHistory";
        DROP TABLE recruitment."Applications";
        DROP TABLE recruitment."Documents";
        DROP TABLE recruitment."Jobs";
        DROP TABLE recruitment."Memberships";
        DROP TABLE recruitment."Organizations";
        DROP TABLE recruitment."Profiles";
        DROP TABLE recruitment."Users";
        """);
}
