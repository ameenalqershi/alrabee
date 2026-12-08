using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationOutbox_event",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                schema: "recruitment",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEventId",
                schema: "recruitment",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                schema: "recruitment",
                table: "ApplicationOutbox",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FailedAt",
                schema: "recruitment",
                table: "ApplicationOutbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAt",
                schema: "recruitment",
                table: "ApplicationOutbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                schema: "recruitment",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationStatusUpdates = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPreferences", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_NotificationPreferences_PublicAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_ApplicationId",
                schema: "recruitment",
                table: "Notifications",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_SourceEventId",
                schema: "recruitment",
                table: "Notifications",
                column: "SourceEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_CreatedAt_Id",
                schema: "recruitment",
                table: "Notifications",
                columns: new[] { "UserId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationOutbox_NextAttemptAt_OccurredAt_Id",
                schema: "recruitment",
                table: "ApplicationOutbox",
                columns: new[] { "NextAttemptAt", "OccurredAt", "Id" },
                filter: "\"ProcessedAt\" IS NULL AND \"FailedAt\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOutbox_attempts",
                schema: "recruitment",
                table: "ApplicationOutbox",
                sql: "\"Attempts\" BETWEEN 0 AND 5 AND (\"FailedAt\" IS NULL OR (\"Attempts\" = 5 AND \"ProcessedAt\" IS NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOutbox_event",
                schema: "recruitment",
                table: "ApplicationOutbox",
                sql: "\"EventType\" IN ('Application.Submitted','Application.Review','Application.Interview','Application.Accepted','Application.Rejected','Application.Withdrawn')");

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_ApplicationOutbox_SourceEventId",
                schema: "recruitment",
                table: "Notifications",
                column: "SourceEventId",
                principalSchema: "recruitment",
                principalTable: "ApplicationOutbox",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Applications_ApplicationId",
                schema: "recruitment",
                table: "Notifications",
                column: "ApplicationId",
                principalSchema: "recruitment",
                principalTable: "Applications",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Never silently discard newly generated notifications, preferences, or delivery history.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM recruitment."NotificationPreferences")
                    OR EXISTS (SELECT 1 FROM recruitment."Notifications" WHERE "SourceEventId" IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM recruitment."ApplicationOutbox" WHERE "EventType" <> 'Application.Submitted' OR "Attempts" <> 0 OR "FailedAt" IS NOT NULL OR "NextAttemptAt" IS NOT NULL)
                  THEN RAISE EXCEPTION 'Notification downgrade requires an explicit backup and data migration'; END IF;
                END $$;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_ApplicationOutbox_SourceEventId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Applications_ApplicationId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropTable(
                name: "NotificationPreferences",
                schema: "recruitment");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_ApplicationId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_SourceEventId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId_CreatedAt_Id",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_ApplicationOutbox_NextAttemptAt_OccurredAt_Id",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationOutbox_attempts",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApplicationOutbox_event",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "SourceEventId",
                schema: "recruitment",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "Attempts",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.DropColumn(
                name: "FailedAt",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.DropColumn(
                name: "NextAttemptAt",
                schema: "recruitment",
                table: "ApplicationOutbox");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApplicationOutbox_event",
                schema: "recruitment",
                table: "ApplicationOutbox",
                sql: "\"EventType\" = 'Application.Submitted'");
        }
    }
}
