using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrivateCvSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentSecurity",
                schema: "recruitment",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ScannedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentSecurity", x => x.DocumentId);
                    table.CheckConstraint("CK_DocumentSecurity_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.CheckConstraint("CK_DocumentSecurity_scan", "\"Status\" NOT IN ('Clean','Rejected') OR \"ScannedAt\" IS NOT NULL");
                    table.CheckConstraint("CK_DocumentSecurity_status", "\"Status\" IN ('Quarantined','Clean','Rejected','Deleted')");
                    table.ForeignKey(
                        name: "FK_DocumentSecurity_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "recruitment",
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentSecurity",
                schema: "recruitment");
        }
    }
}
