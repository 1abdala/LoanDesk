using LoanDesk.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.IntegrationTests.Persistence;

/// <summary>A fresh in-memory database per test; each call to NewContext() is a separate unit of work.</summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<LoanDeskDbContext> _options;

    public SqliteTestDatabase()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<LoanDeskDbContext>().UseSqlite(_connection).Options;
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public LoanDeskDbContext NewContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}
