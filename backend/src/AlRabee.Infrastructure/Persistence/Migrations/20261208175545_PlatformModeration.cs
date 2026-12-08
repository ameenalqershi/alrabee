using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlatformModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ModerationRevision",
                schema: "recruitment",
                table: "PublicAccounts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "Suspended",
                schema: "recruitment",
                table: "PublicAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "JobReports",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReporterId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobReports", x => x.Id);
                    table.CheckConstraint("CK_JobReports_category", "\"Category\" IN ('Misleading','Fraud','Inappropriate','Other')");
                    table.CheckConstraint("CK_JobReports_description", "length(btrim(\"Description\")) > 0");
                    table.CheckConstraint("CK_JobReports_revision", "\"Revision\" >= 0");
                    table.CheckConstraint("CK_JobReports_status", "\"Status\" IN ('Submitted','Review','Resolved','Dismissed')");
                    table.ForeignKey(
                        name: "FK_JobReports_Jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "recruitment",
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobReports_PublicAccounts_ReporterId",
                        column: x => x.ReporterId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ModerationDecisions",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: true),
                    AccountUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModerationDecisions", x => x.Id);
                    table.CheckConstraint("CK_ModerationDecisions_reason", "length(btrim(\"Reason\")) > 0");
                    table.CheckConstraint("CK_ModerationDecisions_revision", "\"Revision\" > 0");
                    table.CheckConstraint("CK_ModerationDecisions_target", "(\"ReportId\" IS NULL) <> (\"AccountUserId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_ModerationDecisions_JobReports_ReportId",
                        column: x => x.ReportId,
                        principalSchema: "recruitment",
                        principalTable: "JobReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationDecisions_PublicAccounts_AccountUserId",
                        column: x => x.AccountUserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationDecisions_StaffAccounts_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PublicAccounts_moderation",
                schema: "recruitment",
                table: "PublicAccounts",
                sql: "\"ModerationRevision\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_JobReports_JobId",
                schema: "recruitment",
                table: "JobReports",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_JobReports_ReporterId_CreatedAt",
                schema: "recruitment",
                table: "JobReports",
                columns: new[] { "ReporterId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobReports_ReporterId_JobId",
                schema: "recruitment",
                table: "JobReports",
                columns: new[] { "ReporterId", "JobId" },
                unique: true,
                filter: "\"Status\" IN ('Submitted','Review')");

            migrationBuilder.CreateIndex(
                name: "IX_JobReports_Status_Id",
                schema: "recruitment",
                table: "JobReports",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ModerationDecisions_AccountUserId_Revision",
                schema: "recruitment",
                table: "ModerationDecisions",
                columns: new[] { "AccountUserId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModerationDecisions_ActorId",
                schema: "recruitment",
                table: "ModerationDecisions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationDecisions_ReportId_Revision",
                schema: "recruitment",
                table: "ModerationDecisions",
                columns: new[] { "ReportId", "Revision" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModerationDecisions",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "JobReports",
                schema: "recruitment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PublicAccounts_moderation",
                schema: "recruitment",
                table: "PublicAccounts");

            migrationBuilder.DropColumn(
                name: "ModerationRevision",
                schema: "recruitment",
                table: "PublicAccounts");

            migrationBuilder.DropColumn(
                name: "Suspended",
                schema: "recruitment",
                table: "PublicAccounts");
        }
    }
}
