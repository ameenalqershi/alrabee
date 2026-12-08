using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffCandidateManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationEvaluations",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationRevision = table.Column<long>(type: "bigint", nullable: false),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationEvaluations", x => x.Id);
                    table.CheckConstraint("CK_ApplicationEvaluations_note", "length(btrim(\"Note\")) > 0");
                    table.CheckConstraint("CK_ApplicationEvaluations_revision", "\"ApplicationRevision\" >= 0");
                    table.ForeignKey(
                        name: "FK_ApplicationEvaluations_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "recruitment",
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApplicationEvaluations_StaffAccounts_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_JobId_CreatedAt_Id",
                schema: "recruitment",
                table: "Applications",
                columns: new[] { "JobId", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_JobId_Status_CreatedAt_Id",
                schema: "recruitment",
                table: "Applications",
                columns: new[] { "JobId", "Status", "CreatedAt", "Id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEvaluations_ActorUserId",
                schema: "recruitment",
                table: "ApplicationEvaluations",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEvaluations_ApplicationId_CreatedAt_Id",
                schema: "recruitment",
                table: "ApplicationEvaluations",
                columns: new[] { "ApplicationId", "CreatedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationEvaluations",
                schema: "recruitment");

            migrationBuilder.DropIndex(
                name: "IX_Applications_JobId_CreatedAt_Id",
                schema: "recruitment",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_JobId_Status_CreatedAt_Id",
                schema: "recruitment",
                table: "Applications");
        }
    }
}
