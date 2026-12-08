using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecruitmentCoordination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Interviews",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    TimeZone = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Instructions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Interviews", x => x.Id);
                    table.CheckConstraint("CK_Interviews_dates", "\"StartsAt\">\"CreatedAt\"");
                    table.CheckConstraint("CK_Interviews_duration", "\"DurationMinutes\" BETWEEN 15 AND 180");
                    table.CheckConstraint("CK_Interviews_mode", "\"Mode\" IN ('InPerson','Remote')");
                    table.CheckConstraint("CK_Interviews_revision", "\"Revision\">=0");
                    table.CheckConstraint("CK_Interviews_state", "\"Status\" IN ('Invited','Confirmed','Declined','Cancelled','Completed')");
                    table.ForeignKey(
                        name: "FK_Interviews_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "recruitment",
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interviews_StaffAccounts_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "recruitment",
                        principalTable: "StaffAccounts",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffingMessages",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderRole = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffingMessages", x => x.Id);
                    table.CheckConstraint("CK_StaffingMessages_body", "length(btrim(\"Body\"))>0");
                    table.CheckConstraint("CK_StaffingMessages_role", "\"SenderRole\" IN ('Employer','Staff')");
                    table.ForeignKey(
                        name: "FK_StaffingMessages_StaffingRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "recruitment",
                        principalTable: "StaffingRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffingMessages_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InterviewHistory",
                schema: "recruitment",
                columns: table => new
                {
                    InterviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorRole = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewHistory", x => new { x.InterviewId, x.Revision });
                    table.CheckConstraint("CK_InterviewHistory_revision", "\"Revision\">=0");
                    table.CheckConstraint("CK_InterviewHistory_role", "\"ActorRole\" IN ('Staff','Candidate')");
                    table.CheckConstraint("CK_InterviewHistory_state", "\"Status\" IN ('Invited','Confirmed','Declined','Cancelled','Completed')");
                    table.ForeignKey(
                        name: "FK_InterviewHistory_Interviews_InterviewId",
                        column: x => x.InterviewId,
                        principalSchema: "recruitment",
                        principalTable: "Interviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InterviewHistory_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "recruitment",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewHistory_ActorId",
                schema: "recruitment",
                table: "InterviewHistory",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_Interviews_ApplicationId",
                schema: "recruitment",
                table: "Interviews",
                column: "ApplicationId",
                unique: true,
                filter: "\"Status\" IN ('Invited','Confirmed')");

            migrationBuilder.CreateIndex(
                name: "IX_Interviews_CreatedBy",
                schema: "recruitment",
                table: "Interviews",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Interviews_StartsAt",
                schema: "recruitment",
                table: "Interviews",
                column: "StartsAt");

            migrationBuilder.CreateIndex(
                name: "IX_Interviews_Status_Id",
                schema: "recruitment",
                table: "Interviews",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingMessages_ActorId_CreatedAt",
                schema: "recruitment",
                table: "StaffingMessages",
                columns: new[] { "ActorId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingMessages_RequestId_Id",
                schema: "recruitment",
                table: "StaffingMessages",
                columns: new[] { "RequestId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffingMessages_SenderRole_Id",
                schema: "recruitment",
                table: "StaffingMessages",
                columns: new[] { "SenderRole", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS (SELECT 1 FROM recruitment."StaffingMessages") OR EXISTS (SELECT 1 FROM recruitment."Interviews")
                THEN RAISE EXCEPTION 'Coordination history requires explicit backup and data migration before downgrade'; END IF; END $$;
                """);
            migrationBuilder.DropTable(
                name: "InterviewHistory",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "StaffingMessages",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "Interviews",
                schema: "recruitment");
        }
    }
}
