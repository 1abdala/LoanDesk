using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LoanDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessingTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "BankProcessingDays",
                table: "LoanApplications",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAtUtc",
                table: "LoanApplications",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "TotalProcessingDays",
                table: "LoanApplications",
                type: "float",
                nullable: true);

            // Data migration (hand-written): fill the new columns for applications decided before
            // this release, from the audit trail. Time in Info Requested is
            //   sum(end of each period) - sum(start of each period)
            // because every period starts with an entry TO InfoRequested and ends with the next
            // entry FROM InfoRequested, and a decided application has no open period. This avoids
            // pairing rows in SQL; the domain does the same calculation by walking the entries.
            // Times are measured from a fixed date: starts and ends come in pairs, so it cancels out.
            migrationBuilder.SqlAfterSchemaChanges("""
                UPDATE la
                SET la.DecidedAtUtc = d.DecidedAtUtc,
                    la.TotalProcessingDays = DATEDIFF_BIG(SECOND, la.SubmittedAtUtc, d.DecidedAtUtc) / 86400.0,
                    la.BankProcessingDays = (DATEDIFF_BIG(SECOND, la.SubmittedAtUtc, d.DecidedAtUtc) - ISNULL(w.Seconds, 0)) / 86400.0
                FROM LoanApplications la
                CROSS APPLY (
                    SELECT MAX(ae.OccurredAtUtc) AS DecidedAtUtc
                    FROM AuditEntries ae
                    WHERE ae.LoanApplicationId = la.Id AND ae.Action IN ('Approve', 'Reject')) d
                OUTER APPLY (
                    SELECT SUM(CASE WHEN ae.FromStatus = 'InfoRequested' THEN 1 ELSE -1 END
                               * DATEDIFF_BIG(SECOND, '2000-01-01', ae.OccurredAtUtc)) AS Seconds
                    FROM AuditEntries ae
                    WHERE ae.LoanApplicationId = la.Id
                      AND (ae.ToStatus = 'InfoRequested' OR ae.FromStatus = 'InfoRequested')) w
                WHERE la.Status IN ('Approved', 'Rejected') AND la.DecidedAtUtc IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BankProcessingDays",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "DecidedAtUtc",
                table: "LoanApplications");

            migrationBuilder.DropColumn(
                name: "TotalProcessingDays",
                table: "LoanApplications");
        }
    }
}
