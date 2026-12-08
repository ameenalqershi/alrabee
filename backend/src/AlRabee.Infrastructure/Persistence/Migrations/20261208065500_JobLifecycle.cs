using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <summary>Adds revision tracking and administrative history without rewriting legacy jobs.</summary>
    public partial class JobLifecycle : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Revision", schema: "recruitment", table: "Jobs",
                type: "bigint", nullable: false, defaultValue: 0L);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Jobs_revision", schema: "recruitment", table: "Jobs",
                sql: "\"Revision\" >= 0");

            migrationBuilder.CreateTable(
                name: "JobHistory", schema: "recruitment",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobHistory", x => new { x.JobId, x.Revision });
                    table.CheckConstraint("CK_JobHistory_reason", "length(btrim(\"Reason\")) > 0");
                    table.CheckConstraint("CK_JobHistory_revision", "\"Revision\" >= 0");
                    table.CheckConstraint("CK_JobHistory_status", "(\"FromStatus\" IS NULL OR \"FromStatus\" IN ('Draft','Pending','Published','Closed','Rejected')) AND \"ToStatus\" IN ('Draft','Pending','Published','Closed','Rejected')");
                    table.ForeignKey(
                        name: "FK_JobHistory_Jobs_JobId", column: x => x.JobId,
                        principalSchema: "recruitment", principalTable: "Jobs", principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JobHistory_Users_ActorUserId", column: x => x.ActorUserId,
                        principalSchema: "recruitment", principalTable: "Users", principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobHistory_ActorUserId", schema: "recruitment",
                table: "JobHistory", column: "ActorUserId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "JobHistory", schema: "recruitment");
            migrationBuilder.DropCheckConstraint(name: "CK_Jobs_revision", schema: "recruitment", table: "Jobs");
            migrationBuilder.DropColumn(name: "Revision", schema: "recruitment", table: "Jobs");
        }
    }
}
