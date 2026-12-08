using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffingLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StaffingEmployerActions",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffingRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingEmployerActions", x => x.Id);
                    table.CheckConstraint("CK_StaffingEmployerActions_revision", "\"Revision\" > 0");
                    table.CheckConstraint("CK_StaffingEmployerActions_transition", "(\"FromStatus\" = 'NeedsInformation' AND \"ToStatus\" = 'Submitted') OR (\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved') AND \"ToStatus\" = 'CancellationRequested')");
                    table.ForeignKey(
                        name: "FK_StaffingEmployerActions_StaffingRequests_StaffingRequestId",
                        column: x => x.StaffingRequestId,
                        principalSchema: "recruitment",
                        principalTable: "StaffingRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingEmployerActions_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffingSubmissions",
                schema: "recruitment",
                columns: table => new
                {
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StaffingRequestId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingSubmissions", x => new { x.ActorUserId, x.OrganizationId, x.Key });
                    table.CheckConstraint("CK_StaffingSubmissions_fingerprint", "\"Fingerprint\" ~ '^[0-9A-F]{64}$'");
                    table.ForeignKey(
                        name: "FK_StaffingSubmissions_StaffingRequests_StaffingRequestId_Orga~",
                        columns: x => new { x.StaffingRequestId, x.OrganizationId },
                        principalSchema: "recruitment",
                        principalTable: "StaffingRequests",
                        principalColumns: new[] { "Id", "OrganizationId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingSubmissions_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingEmployerActions_ActorUserId",
                schema: "recruitment",
                table: "StaffingEmployerActions",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingEmployerActions_StaffingRequestId_Revision",
                schema: "recruitment",
                table: "StaffingEmployerActions",
                columns: new[] { "StaffingRequestId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffingSubmissions_StaffingRequestId_OrganizationId",
                schema: "recruitment",
                table: "StaffingSubmissions",
                columns: new[] { "StaffingRequestId", "OrganizationId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StaffingEmployerActions",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "StaffingSubmissions",
                schema: "recruitment");
        }
    }
}
