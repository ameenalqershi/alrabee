using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicJobSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            // The extension's word classification must recognize Arabic letters.
            // Fail before changing Jobs rather than silently creating an ineffective index.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF current_setting('server_encoding') <> 'UTF8' OR
                       cardinality(show_trgm('فريدبحثتجريبي')) <= 3 THEN
                        RAISE EXCEPTION 'AlRabee public search requires a UTF8 database locale supporting Arabic trigrams (for example C.UTF-8). Qualify a migrated copy before production.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AddColumn<string>(
                name: "SearchCity",
                schema: "recruitment",
                table: "Jobs",
                type: "text",
                nullable: false,
                computedColumnSql: "regexp_replace(translate(lower(\"City\"), 'أإآٱى', 'ااااي'), '[ً-ٰٟـ]', '', 'g')",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                schema: "recruitment",
                table: "Jobs",
                type: "text",
                nullable: false,
                computedColumnSql: "regexp_replace(translate(lower(\"Title\" || ' ' || \"Description\"), 'أإآٱى', 'ااااي'), '[ً-ٰٟـ]', '', 'g')",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "PublishedAt", "Id" },
                descending: new bool[0],
                filter: "\"Status\" = 'Published' AND \"PublishedByAdminId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_SearchCity_EmploymentType_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "SearchCity", "EmploymentType", "PublishedAt", "Id" },
                descending: new[] { false, false, true, true },
                filter: "\"Status\" = 'Published' AND \"PublishedByAdminId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_SearchText",
                schema: "recruitment",
                table: "Jobs",
                column: "SearchText",
                filter: "\"Status\" = 'Published' AND \"PublishedByAdminId\" IS NOT NULL")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Jobs_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_SearchCity_EmploymentType_PublishedAt_Id",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_SearchText",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "SearchCity",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "SearchText",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}
