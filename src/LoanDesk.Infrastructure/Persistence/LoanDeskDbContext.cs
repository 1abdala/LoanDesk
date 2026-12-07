using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence.Converters;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Infrastructure.Persistence;

/// <summary>
/// One database for the loan data and the ASP.NET Core Identity tables (AspNetUsers, AspNetRoles, ...).
/// </summary>
public sealed class LoanDeskDbContext(DbContextOptions<LoanDeskDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<LoanApplication> LoanApplications => Set<LoanApplication>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity's own table mappings must be applied first.
        base.OnModelCreating(modelBuilder);

        // Picks up every IEntityTypeConfiguration<T> class in this assembly.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LoanDeskDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enums are stored as readable text ("PendingApproval"), not numbers,
        // so the data still makes sense if the enum order ever changes.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);

        // Money in MYR: 18 digits, 2 decimals.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

        // All timestamps are UTC (A-13); mark them as UTC when they are read back.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }
}
