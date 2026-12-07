using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.IntegrationTests.Persistence;

public class ModelAndMigrationTests
{
    // Uses the real SQL Server provider. No connection is opened: these tests only
    // compare the C# model with the migrations compiled into the Infrastructure project.
    private static LoanDeskDbContext CreateSqlServerContext() =>
        new(new DbContextOptionsBuilder<LoanDeskDbContext>()
            .UseSqlServer("Server=unused;Database=unused")
            .Options);

    [Fact]
    public void Migrations_are_up_to_date_with_the_model()
    {
        using var context = CreateSqlServerContext();

        // Fails if someone changes an entity or configuration but forgets
        // to run 'dotnet ef migrations add'.
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData(typeof(SupportingDocument))]
    [InlineData(typeof(AuditEntry))]
    public void Child_rows_require_a_parent_application(Type childType)
    {
        // Regression test for BUG-001 in DEBUGGING.md (nullable LoanApplicationId).
        using var context = CreateSqlServerContext();

        var foreignKey = Assert.Single(context.Model.FindEntityType(childType)!.GetForeignKeys());

        Assert.True(foreignKey.IsRequired);
    }
}
