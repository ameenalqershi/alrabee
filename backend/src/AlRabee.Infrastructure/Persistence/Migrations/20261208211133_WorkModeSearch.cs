using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkModeSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WorkMode",
                schema: "recruitment",
                table: "StaffingRequests",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkMode",
                schema: "recruitment",
                table: "Jobs",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StaffingRequests_work_mode",
                schema: "recruitment",
                table: "StaffingRequests",
                sql: " \"WorkMode\" IS NULL OR \"WorkMode\" IN ('OnSite','Remote','Hybrid') ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StaffingRequests_work_mode_city",
                schema: "recruitment",
                table: "StaffingRequests",
                sql: " \"WorkMode\" IS NULL OR \"WorkMode\" = 'Remote' OR length(btrim(\"City\")) > 0 ");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_WorkMode_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "WorkMode", "PublishedAt", "Id" },
                descending: new[] { false, true, true },
                filter: "\"Status\" = 'Published' AND \"PublishedByAdminId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_work_mode",
                schema: "recruitment",
                table: "Jobs",
                sql: " \"WorkMode\" IS NULL OR \"WorkMode\" IN ('OnSite','Remote','Hybrid') ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_work_mode_city",
                schema: "recruitment",
                table: "Jobs",
                sql: " \"WorkMode\" IS NULL OR \"WorkMode\" = 'Remote' OR length(btrim(\"City\")) > 0 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StaffingRequests_work_mode",
                schema: "recruitment",
                table: "StaffingRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StaffingRequests_work_mode_city",
                schema: "recruitment",
                table: "StaffingRequests");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_WorkMode_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_work_mode",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_work_mode_city",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "WorkMode",
                schema: "recruitment",
                table: "StaffingRequests");

            migrationBuilder.DropColumn(
                name: "WorkMode",
                schema: "recruitment",
                table: "Jobs");
        }
    }
}
