using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PublicAccounts",
                schema: "recruitment",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicAccounts", x => x.UserId);
                    table.CheckConstraint("CK_PublicAccounts_email", "length(btrim(\"Email\")) > 0");
                    table.CheckConstraint("CK_PublicAccounts_kind", "\"Kind\" IN ('Candidate','Employer')");
                    table.ForeignKey(
                        name: "FK_PublicAccounts_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmailVerifications",
                schema: "recruitment",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailVerifications", x => x.UserId);
                    table.CheckConstraint("CK_EmailVerifications_consumed", "\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\")");
                    table.CheckConstraint("CK_EmailVerifications_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.CheckConstraint("CK_EmailVerifications_expiry", "\"ExpiresAt\" > \"IssuedAt\"");
                    table.ForeignKey(
                        name: "FK_EmailVerifications_PublicAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailVerifications_Digest",
                schema: "recruitment",
                table: "EmailVerifications",
                column: "Digest",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailVerifications",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "PublicAccounts",
                schema: "recruitment");
        }
    }
}
