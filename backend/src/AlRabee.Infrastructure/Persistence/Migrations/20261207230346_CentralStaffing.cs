using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CentralStaffing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StaffingRequestId",
                schema: "recruitment",
                table: "Jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StaffingRequests",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Headcount = table.Column<int>(type: "integer", nullable: false),
                    City = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    EmploymentType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Requirements = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingRequests", x => x.Id);
                    table.UniqueConstraint("AK_StaffingRequests_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
                    table.CheckConstraint("CK_StaffingRequests_dates", "\"UpdatedAt\" >= \"CreatedAt\"");
                    table.CheckConstraint("CK_StaffingRequests_headcount", "\"Headcount\" > 0");
                    table.CheckConstraint("CK_StaffingRequests_revision", "\"Revision\" >= 0");
                    table.CheckConstraint("CK_StaffingRequests_status", "\"Status\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled')");
                    table.CheckConstraint("CK_StaffingRequests_title", "length(btrim(\"Title\")) > 0");
                    table.ForeignKey(
                        name: "FK_StaffingRequests_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalSchema: "recruitment",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingRequests_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffingDecisions",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffingRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ToStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingDecisions", x => x.Id);
                    table.CheckConstraint("CK_StaffingDecisions_reason", "length(btrim(\"Reason\")) > 0");
                    table.CheckConstraint("CK_StaffingDecisions_status", "\"FromStatus\" IN ('Submitted','UnderReview','NeedsInformation','Approved','Rejected','CancellationRequested','Cancelled') AND \"ToStatus\" IN ('UnderReview','NeedsInformation','Approved','Rejected','Cancelled') AND \"FromStatus\" <> \"ToStatus\"");
                    table.ForeignKey(
                        name: "FK_StaffingDecisions_StaffingRequests_StaffingRequestId",
                        column: x => x.StaffingRequestId,
                        principalSchema: "recruitment",
                        principalTable: "StaffingRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingDecisions_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                column: "CreatedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                column: "PublishedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_StaffingRequestId_OrganizationId",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "StaffingRequestId", "OrganizationId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_central_origin",
                schema: "recruitment",
                table: "Jobs",
                sql: "(\"StaffingRequestId\" IS NULL AND \"CreatedByAdminId\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"StaffingRequestId\" IS NOT NULL AND \"CreatedByAdminId\" IS NOT NULL AND ((\"PublishedAt\" IS NULL AND \"PublishedByAdminId\" IS NULL) OR (\"PublishedAt\" IS NOT NULL AND \"PublishedByAdminId\" IS NOT NULL)))");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingDecisions_AdminUserId",
                schema: "recruitment",
                table: "StaffingDecisions",
                column: "AdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffingDecisions_StaffingRequestId_OccurredAt",
                schema: "recruitment",
                table: "StaffingDecisions",
                columns: new[] { "StaffingRequestId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingRequests_OrganizationId_CreatedAt",
                schema: "recruitment",
                table: "StaffingRequests",
                columns: new[] { "OrganizationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingRequests_Status_CreatedAt",
                schema: "recruitment",
                table: "StaffingRequests",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingRequests_SubmittedByUserId",
                schema: "recruitment",
                table: "StaffingRequests",
                column: "SubmittedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Jobs_StaffingRequests_StaffingRequestId_OrganizationId",
                schema: "recruitment",
                table: "Jobs",
                columns: new[] { "StaffingRequestId", "OrganizationId" },
                principalSchema: "recruitment",
                principalTable: "StaffingRequests",
                principalColumns: new[] { "Id", "OrganizationId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Jobs_Users_CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                column: "CreatedByAdminId",
                principalSchema: "recruitment",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Jobs_Users_PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs",
                column: "PublishedByAdminId",
                principalSchema: "recruitment",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Jobs_StaffingRequests_StaffingRequestId_OrganizationId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropForeignKey(
                name: "FK_Jobs_Users_CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropForeignKey(
                name: "FK_Jobs_Users_PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropTable(
                name: "StaffingDecisions",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "StaffingRequests",
                schema: "recruitment");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_StaffingRequestId_OrganizationId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Jobs_central_origin",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "CreatedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "PublishedByAdminId",
                schema: "recruitment",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "StaffingRequestId",
                schema: "recruitment",
                table: "Jobs");
        }
    }
}
