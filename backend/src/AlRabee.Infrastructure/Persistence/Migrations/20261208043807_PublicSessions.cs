using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PublicSessions",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccessDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AccessExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicSessions", x => x.Id);
                    table.CheckConstraint("CK_PublicSessions_dates", "\"ExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" > \"CreatedAt\" AND \"AccessExpiresAt\" <= \"ExpiresAt\"");
                    table.CheckConstraint("CK_PublicSessions_digest", "\"AccessDigest\" ~ '^[0-9A-F]{64}$'");
                    table.CheckConstraint("CK_PublicSessions_revoked", "\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\"");
                    table.ForeignKey(
                        name: "FK_PublicSessions_PublicAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshGrants",
                schema: "recruitment",
                columns: table => new
                {
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshGrants", x => x.Digest);
                    table.CheckConstraint("CK_RefreshGrants_dates", "\"ConsumedAt\" IS NULL OR \"ConsumedAt\" >= \"IssuedAt\"");
                    table.CheckConstraint("CK_RefreshGrants_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.ForeignKey(
                        name: "FK_RefreshGrants_PublicSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "recruitment",
                        principalTable: "PublicSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PublicSessions_AccessDigest",
                schema: "recruitment",
                table: "PublicSessions",
                column: "AccessDigest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicSessions_UserId_ExpiresAt",
                schema: "recruitment",
                table: "PublicSessions",
                columns: new[] { "UserId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshGrants_SessionId",
                schema: "recruitment",
                table: "RefreshGrants",
                column: "SessionId",
                unique: true,
                filter: "\"ConsumedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RefreshGrants",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "PublicSessions",
                schema: "recruitment");
        }
    }
}
