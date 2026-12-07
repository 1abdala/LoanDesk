using LoanDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace LoanDesk.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real API in memory, but swaps SQL Server for an in-memory SQLite
/// database so tests need no database server (also on the CI runner).
/// </summary>
public sealed class LoanDeskApiFactory : WebApplicationFactory<Program>
{
    // An in-memory SQLite database lives only as long as its connection is open,
    // so one connection is kept open for the lifetime of the factory.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <summary>Uploaded files go to a temporary folder that is deleted after the tests.</summary>
    public string DocumentStoragePath { get; } =
        Path.Combine(Path.GetTempPath(), "loandesk-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Test-only key. Real keys live in user-secrets / Azure configuration.</summary>
    public const string TestSigningKey = "integration-tests-signing-key-not-a-real-secret-0123456789";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        // "Testing" environment: appsettings.Development.json, the demo seeder and
        // Swagger are not used, so tests depend only on what they set up themselves.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LoanDesk", "replaced-by-sqlite-below");
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("DocumentStorage:RootPath", DocumentStoragePath);

        builder.ConfigureTestServices(services =>
        {
            // Remove the SQL Server registration made in Program.cs. Since EF Core 9 the
            // provider is stored in IDbContextOptionsConfiguration<T>, so both must go.
            services.RemoveAll<DbContextOptions<LoanDeskDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<LoanDeskDbContext>>();
            services.AddDbContext<LoanDeskDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        // Tests use EnsureCreated (schema from the model) rather than the SQL Server migrations.
        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>().Database.EnsureCreated();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            if (Directory.Exists(DocumentStoragePath)) Directory.Delete(DocumentStoragePath, recursive: true);
        }
    }
}
