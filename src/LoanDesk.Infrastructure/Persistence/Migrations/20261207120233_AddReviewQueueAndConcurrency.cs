using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LoanDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewQueueAndConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAtUtc",
                table: "LoanApplications",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "LoanApplications",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Data migration (hand-written): applications submitted before this column existed
            // get their first submission time from the audit trail, so the queue order is correct.
            migrationBuilder.SqlAfterSchemaChanges("""
                UPDATE la
                SET la.SubmittedAtUtc = (
                    SELECT MIN(ae.OccurredAtUtc)
                    FROM AuditEntries ae
                    WHERE ae.LoanApplicationId = la.Id AND ae.Action = 'Submit')
                FROM LoanApplications la
                WHERE la.SubmittedAtUtc IS NULL AND la.Status <> 'Draft';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_LoanApplications_SubmittedAtUtc",
                table: "LoanApplications",
                column: "SubmittedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LoanApplications_SubmittedAtUtc",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "SubmittedAtUtc",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "LoanApplications");
        }
    }
}
