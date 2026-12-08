using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Reason",
                schema: "recruitment",
                table: "StatusHistory",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                schema: "recruitment",
                table: "StatusHistory",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Revision",
                schema: "recruitment",
                table: "Applications",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "IX_StatusHistory_ApplicationId_Revision",
                schema: "recruitment",
                table: "StatusHistory",
                columns: new[] { "ApplicationId", "Revision" },
                unique: true,
                filter: "\"Revision\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StatusHistory_revision",
                schema: "recruitment",
                table: "StatusHistory",
                sql: "\"Revision\" IS NULL OR \"Revision\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Applications_revision",
                schema: "recruitment",
                table: "Applications",
                sql: "\"Revision\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StatusHistory_ApplicationId_Revision",
                schema: "recruitment",
                table: "StatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StatusHistory_revision",
                schema: "recruitment",
                table: "StatusHistory");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Applications_revision",
                schema: "recruitment",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "Reason",
                schema: "recruitment",
                table: "StatusHistory");

            migrationBuilder.DropColumn(
                name: "Revision",
                schema: "recruitment",
                table: "StatusHistory");

            migrationBuilder.DropColumn(
                name: "Revision",
                schema: "recruitment",
                table: "Applications");
        }
    }
}
