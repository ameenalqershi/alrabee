using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CandidateProfileDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DetailsJson",
                schema: "recruitment",
                table: "Profiles",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                schema: "recruitment",
                table: "Profiles",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Profiles_version",
                schema: "recruitment",
                table: "Profiles",
                sql: "\"Version\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Profiles_version",
                schema: "recruitment",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "DetailsJson",
                schema: "recruitment",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "recruitment",
                table: "Profiles");
        }
    }
}
