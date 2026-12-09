using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlRabee.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IdentityMailDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MailAttempts",
                schema: "recruitment",
                table: "PasswordRecoveries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MailNextAttemptAt",
                schema: "recruitment",
                table: "PasswordRecoveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingMail",
                schema: "recruitment",
                table: "PasswordRecoveries",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MailAttempts",
                schema: "recruitment",
                table: "EmailVerifications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MailNextAttemptAt",
                schema: "recruitment",
                table: "EmailVerifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingMail",
                schema: "recruitment",
                table: "EmailVerifications",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PasswordRecoveries_MailNextAttemptAt_UserId",
                schema: "recruitment",
                table: "PasswordRecoveries",
                columns: new[] { "MailNextAttemptAt", "UserId" },
                filter: "\"PendingMail\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PasswordRecoveries_mail",
                schema: "recruitment",
                table: "PasswordRecoveries",
                sql: "(\"PendingMail\" IS NULL AND \"MailNextAttemptAt\" IS NULL AND \"MailAttempts\" = 0) OR (\"PendingMail\" IS NOT NULL AND \"MailNextAttemptAt\" IS NOT NULL AND \"MailAttempts\" BETWEEN 0 AND 100 AND \"ConsumedAt\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_EmailVerifications_MailNextAttemptAt_UserId",
                schema: "recruitment",
                table: "EmailVerifications",
                columns: new[] { "MailNextAttemptAt", "UserId" },
                filter: "\"PendingMail\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmailVerifications_mail",
                schema: "recruitment",
                table: "EmailVerifications",
                sql: "(\"PendingMail\" IS NULL AND \"MailNextAttemptAt\" IS NULL AND \"MailAttempts\" = 0) OR (\"PendingMail\" IS NOT NULL AND \"MailNextAttemptAt\" IS NOT NULL AND \"MailAttempts\" BETWEEN 0 AND 100 AND \"ConsumedAt\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PasswordRecoveries_MailNextAttemptAt_UserId",
                schema: "recruitment",
                table: "PasswordRecoveries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PasswordRecoveries_mail",
                schema: "recruitment",
                table: "PasswordRecoveries");

            migrationBuilder.DropIndex(
                name: "IX_EmailVerifications_MailNextAttemptAt_UserId",
                schema: "recruitment",
                table: "EmailVerifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EmailVerifications_mail",
                schema: "recruitment",
                table: "EmailVerifications");

            migrationBuilder.DropColumn(
                name: "MailAttempts",
                schema: "recruitment",
                table: "PasswordRecoveries");

            migrationBuilder.DropColumn(
                name: "MailNextAttemptAt",
                schema: "recruitment",
                table: "PasswordRecoveries");

            migrationBuilder.DropColumn(
                name: "PendingMail",
                schema: "recruitment",
                table: "PasswordRecoveries");

            migrationBuilder.DropColumn(
                name: "MailAttempts",
                schema: "recruitment",
                table: "EmailVerifications");

            migrationBuilder.DropColumn(
                name: "MailNextAttemptAt",
                schema: "recruitment",
                table: "EmailVerifications");

            migrationBuilder.DropColumn(
                name: "PendingMail",
                schema: "recruitment",
                table: "EmailVerifications");
        }
    }
}
