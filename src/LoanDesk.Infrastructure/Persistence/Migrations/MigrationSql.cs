using Microsoft.EntityFrameworkCore.Migrations;

namespace LoanDesk.Infrastructure.Persistence.Migrations;

/// <summary>Helpers for hand-written SQL in migrations.</summary>
internal static class MigrationSql
{
    /// <summary>
    /// Runs SQL that uses columns added earlier in the same migration. The idempotent script
    /// (used for deployment) puts a whole migration into one batch, and SQL Server compiles a
    /// batch before running it, so a reference to a not-yet-added column fails to compile.
    /// EXEC compiles its text only when that statement runs, after the columns exist.
    /// </summary>
    public static void SqlAfterSchemaChanges(this MigrationBuilder migrationBuilder, string sql) =>
        migrationBuilder.Sql($"EXEC(N'{sql.Replace("'", "''")}');");
}
