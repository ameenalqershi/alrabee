using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationPublicProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PublicListing",
                schema: "recruitment",
                table: "Organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Sector",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(600)",
                maxLength: 600,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_Status_PublicListing_Name",
                schema: "recruitment",
                table: "Organizations",
                columns: new[] { "Status", "PublicListing", "Name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Organizations_Status_PublicListing_Name",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PublicListing",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Sector",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Summary",
                schema: "recruitment",
                table: "Organizations");
        }
    }
}
