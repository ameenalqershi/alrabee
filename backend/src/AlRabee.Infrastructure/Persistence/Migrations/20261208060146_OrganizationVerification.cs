using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                schema: "recruitment",
                table: "Organizations",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                schema: "recruitment",
                table: "Organizations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrganizationReviews",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationReviews", x => x.Id);
                    table.CheckConstraint("CK_OrganizationReviews_transition", "(\"FromStatus\" = 'Pending' AND \"ToStatus\" IN ('Verified','Suspended')) OR (\"FromStatus\" = 'Verified' AND \"ToStatus\" IN ('Pending','Suspended')) OR (\"FromStatus\" = 'Suspended' AND \"ToStatus\" = 'Pending')");
                    table.ForeignKey(
                        name: "FK_OrganizationReviews_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "recruitment",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationReviews_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Organizations_version",
                schema: "recruitment",
                table: "Organizations",
                sql: "\"Version\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationReviews_ActorUserId",
                schema: "recruitment",
                table: "OrganizationReviews",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationReviews_OrganizationId_OccurredAt",
                schema: "recruitment",
                table: "OrganizationReviews",
                columns: new[] { "OrganizationId", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationReviews",
                schema: "recruitment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Organizations_version",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "City",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "recruitment",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Website",
                schema: "recruitment",
                table: "Organizations");
        }
    }
}
