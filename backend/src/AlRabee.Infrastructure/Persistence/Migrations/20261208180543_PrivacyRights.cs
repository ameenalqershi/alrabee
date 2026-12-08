using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrivacyRights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Erased",
                schema: "recruitment",
                table: "PublicAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BytesErasedAt",
                schema: "recruitment",
                table: "DocumentSecurity",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ErasureRequests",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ErasureRequests", x => x.Id);
                    table.CheckConstraint("CK_Erasure_decision", "(\"Status\" = 'Pending' AND \"DecidedBy\" IS NULL AND \"Reason\" IS NULL AND \"DecidedAt\" IS NULL) OR (\"Status\" <> 'Pending' AND \"DecidedBy\" IS NOT NULL AND length(btrim(\"Reason\")) > 0 AND \"DecidedAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_Erasure_revision", "\"Revision\" >= 0");
                    table.CheckConstraint("CK_Erasure_status", "\"Status\" IN ('Pending','RestrictedErasure','Rejected')");
                    table.ForeignKey(
                        name: "FK_ErasureRequests_PublicAccounts_UserId",
                        column: x => x.UserId,
                        principalSchema: "recruitment",
                        principalTable: "PublicAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ErasureRequests_StaffAccounts_DecidedBy",
                        column: x => x.DecidedBy,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PublicAccounts_erasure",
                schema: "recruitment",
                table: "PublicAccounts",
                sql: "\"Erased\" = FALSE OR \"Suspended\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentSecurity_Status_BytesErasedAt_DocumentId",
                schema: "recruitment",
                table: "DocumentSecurity",
                columns: new[] { "Status", "BytesErasedAt", "DocumentId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_DocumentSecurity_erased",
                schema: "recruitment",
                table: "DocumentSecurity",
                sql: "\"BytesErasedAt\" IS NULL OR \"Status\" = 'Deleted'");

            migrationBuilder.CreateIndex(
                name: "IX_ErasureRequests_DecidedBy",
                schema: "recruitment",
                table: "ErasureRequests",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ErasureRequests_Status_CreatedAt_Id",
                schema: "recruitment",
                table: "ErasureRequests",
                columns: new[] { "Status", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ErasureRequests_UserId",
                schema: "recruitment",
                table: "ErasureRequests",
                column: "UserId",
                unique: true,
                filter: "\"Status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM recruitment."ErasureRequests") OR EXISTS (SELECT 1 FROM recruitment."PublicAccounts" WHERE "Erased")
                    OR EXISTS (SELECT 1 FROM recruitment."DocumentSecurity" WHERE "BytesErasedAt" IS NOT NULL)
                  THEN RAISE EXCEPTION 'Privacy downgrade requires explicit backup and data migration'; END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "ErasureRequests",
                schema: "recruitment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PublicAccounts_erasure",
                schema: "recruitment",
                table: "PublicAccounts");

            migrationBuilder.DropIndex(
                name: "IX_DocumentSecurity_Status_BytesErasedAt_DocumentId",
                schema: "recruitment",
                table: "DocumentSecurity");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DocumentSecurity_erased",
                schema: "recruitment",
                table: "DocumentSecurity");

            migrationBuilder.DropColumn(
                name: "Erased",
                schema: "recruitment",
                table: "PublicAccounts");

            migrationBuilder.DropColumn(
                name: "BytesErasedAt",
                schema: "recruitment",
                table: "DocumentSecurity");
        }
    }
}
