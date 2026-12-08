using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PasswordRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PasswordRecoveries",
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
                    table.PrimaryKey("PK_PasswordRecoveries", x => x.UserId);
                    table.CheckConstraint("CK_PasswordRecoveries_dates", "\"ExpiresAt\" > \"IssuedAt\" AND (\"ConsumedAt\" IS NULL OR (\"ConsumedAt\" >= \"IssuedAt\" AND \"ConsumedAt\" < \"ExpiresAt\"))");
                    table.CheckConstraint("CK_PasswordRecoveries_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.ForeignKey(
                        name: "FK_PasswordRecoveries_PublicAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PasswordRecoveries_Digest",
                schema: "recruitment",
                table: "PasswordRecoveries",
                column: "Digest",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PasswordRecoveries",
                schema: "recruitment");
        }
    }
}
