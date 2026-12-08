using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CredentialThrottles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CredentialThrottles",
                schema: "recruitment",
                columns: table => new
                {
                    Scope = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Bucket = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    WindowStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CredentialThrottles", x => new { x.Scope, x.Bucket, x.WindowStart });
                    table.CheckConstraint("CK_CredentialThrottles_count", "\"Count\" BETWEEN 1 AND 120");
                    table.CheckConstraint("CK_CredentialThrottles_scope", "\"Scope\" IN ('registration','sessions')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_CredentialThrottles_WindowStart",
                schema: "recruitment",
                table: "CredentialThrottles",
                column: "WindowStart");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CredentialThrottles",
                schema: "recruitment");
        }
    }
}
