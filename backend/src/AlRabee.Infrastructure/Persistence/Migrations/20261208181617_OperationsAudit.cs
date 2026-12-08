using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OperationsAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION recruitment.reject_audit_mutation() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'Audit events are append only'; END $$;
                CREATE TRIGGER audit_events_append_only BEFORE UPDATE OR DELETE ON recruitment."AuditEvents"
                FOR EACH ROW EXECUTE FUNCTION recruitment.reject_audit_mutation();
                """);
            migrationBuilder.AlterColumn<Guid>(
                name: "ActorUserId",
                schema: "recruitment",
                table: "JobHistory",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "WorkerLeases",
                schema: "recruitment",
                columns: table => new
                {
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Token = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastSuccess = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RetryAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerLeases", x => x.Name);
                    table.CheckConstraint("CK_WorkerLeases_failures", "\"ConsecutiveFailures\" BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_WorkerLeases_token", "(\"Token\" IS NULL) = (\"LeaseUntil\" IS NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_ExpiresAt_Id",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "ExpiresAt", "Id" },
                filter: "\"Status\" = 'Published' AND \"CreatedByAdminId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobHistory_actor",
                schema: "recruitment",
                table: "JobHistory",
                sql: "(\"ActorUserId\" IS NULL) = (\"Action\" = 'Expire')");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_Action_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents",
                columns: new[] { "Action", "OccurredAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents",
                columns: new[] { "OccurredAt", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_TargetId_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents",
                columns: new[] { "TargetId", "OccurredAt", "Id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS (SELECT 1 FROM recruitment."JobHistory" WHERE "ActorUserId" IS NULL)
                  THEN RAISE EXCEPTION 'System history must be preserved before downgrade'; END IF; END $$;
                DROP TRIGGER audit_events_append_only ON recruitment."AuditEvents";
                DROP FUNCTION recruitment.reject_audit_mutation();
                """);
            migrationBuilder.DropTable(
                name: "WorkerLeases",
                schema: "recruitment");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_ExpiresAt_Id",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_JobHistory_actor",
                schema: "recruitment",
                table: "JobHistory");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_Action_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents");

            migrationBuilder.DropIndex(
                name: "IX_AuditEvents_TargetId_OccurredAt_Id",
                schema: "recruitment",
                table: "AuditEvents");

            migrationBuilder.AlterColumn<Guid>(
                name: "ActorUserId",
                schema: "recruitment",
                table: "JobHistory",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
