using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationCvSnapshots",
                schema: "recruitment",
                columns: table => new
                {
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OriginalName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ConsentVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ConsentedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationCvSnapshots", x => x.ApplicationId);
                    table.CheckConstraint("CK_ApplicationCvSnapshots_consent", "length(btrim(\"ConsentVersion\")) > 0");
                    table.CheckConstraint("CK_ApplicationCvSnapshots_digest", "\"Digest\" ~ '^[0-9A-F]{64}$'");
                    table.CheckConstraint("CK_ApplicationCvSnapshots_size", "\"SizeBytes\" BETWEEN 1 AND 5242880");
                    table.ForeignKey(
                        name: "FK_ApplicationCvSnapshots_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "recruitment",
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationOutbox",
                schema: "recruitment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationOutbox", x => x.Id);
                    table.CheckConstraint("CK_ApplicationOutbox_dates", "\"ProcessedAt\" IS NULL OR \"ProcessedAt\" >= \"OccurredAt\"");
                    table.CheckConstraint("CK_ApplicationOutbox_event", "\"EventType\" = 'Application.Submitted'");
                    table.ForeignKey(
                        name: "FK_ApplicationOutbox_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "recruitment",
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationOutbox_ApplicationId_EventType",
                schema: "recruitment",
                table: "ApplicationOutbox",
                columns: new[] { "ApplicationId", "EventType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationOutbox_OccurredAt_Id",
                schema: "recruitment",
                table: "ApplicationOutbox",
                columns: new[] { "OccurredAt", "Id" },
                filter: "\"ProcessedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationCvSnapshots",
                schema: "recruitment");

            migrationBuilder.DropTable(
                name: "ApplicationOutbox",
                schema: "recruitment");
        }
    }
}
