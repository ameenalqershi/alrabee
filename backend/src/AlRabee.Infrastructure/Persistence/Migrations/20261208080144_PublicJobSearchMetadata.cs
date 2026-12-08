using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicJobSearchMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "recruitment",
                table: "Jobs",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinimumExperienceYears",
                schema: "recruitment",
                table: "Jobs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SearchCategory",
                schema: "recruitment",
                table: "Jobs",
                type: "text",
                nullable: true,
                computedColumnSql: "regexp_replace(translate(lower(\"Category\"), 'أإآٱى', 'ااااي'), '[ً-ٰٟـ]', '', 'g')",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_SearchCategory_MinimumExperienceYears",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "SearchCategory", "MinimumExperienceYears" },
                filter: "\"Status\" = 'Published' AND \"PublishedByAdminId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_category",
                schema: "recruitment",
                table: "Jobs",
                sql: "\"Category\" IS NULL OR length(btrim(\"Category\")) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_minimum_experience",
                schema: "recruitment",
                table: "Jobs",
                sql: "\"MinimumExperienceYears\" IS NULL OR \"MinimumExperienceYears\" BETWEEN 0 AND 50");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Jobs_SearchCategory_MinimumExperienceYears",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_category",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_minimum_experience",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "SearchCategory",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "MinimumExperienceYears",
                schema: "recruitment",
                table: "Jobs");
        }
    }
}
