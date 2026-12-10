using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicAccountContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                schema: "recruitment",
                table: "PublicAccounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PublicAccounts_phone",
                schema: "recruitment",
                table: "PublicAccounts",
                sql: "\"PhoneNumber\" IS NULL OR \"PhoneNumber\" ~ '^[+]?[0-9]{7,15}$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PublicAccounts_phone",
                schema: "recruitment",
                table: "PublicAccounts");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                schema: "recruitment",
                table: "PublicAccounts");
        }
    }
}
