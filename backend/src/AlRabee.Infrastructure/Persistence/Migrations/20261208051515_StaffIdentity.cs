using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StaffAccounts",
                schema: "recruitment",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ProtectedTotpSeed = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    LastTotpStep = table.Column<long>(type: "bigint", nullable: true),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffAccounts", x => x.UserId);
                    table.CheckConstraint("CK_StaffAccounts_step", "\"LastTotpStep\" IS NULL OR \"LastTotpStep\" >= 0");
                    table.ForeignKey(
                        name: "FK_StaffAccounts_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffPermissions",
                schema: "recruitment",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Permission = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffPermissions", x => new { x.UserId, x.Permission });
                    table.CheckConstraint("CK_StaffPermissions_permission", "\"Permission\" BETWEEN 1 AND 14");
                    table.ForeignKey(
                        name: "FK_StaffPermissions_StaffAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffSessions",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffSessions", x => x.Id);
                    table.CheckConstraint("CK_StaffSessions_dates", "\"ExpiresAt\" > \"CreatedAt\" AND (\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"CreatedAt\")");
                    table.CheckConstraint("CK_StaffSessions_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.ForeignKey(
                        name: "FK_StaffSessions_StaffAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StaffSessions_Digest",
                schema: "recruitment",
                table: "StaffSessions",
                column: "Digest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffSessions_UserId_ExpiresAt",
                schema: "recruitment",
                table: "StaffSessions",
                columns: new[] { "UserId", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StaffPermissions",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "StaffSessions",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "StaffAccounts",
                schema: "recruitment");
        }
    }
}
