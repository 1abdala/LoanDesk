using LoanDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers database access and (later) file storage.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        // Scoped lifetime: one DbContext per HTTP request.
        services.AddDbContext<LoanDeskDbContext>(options => options.UseSqlServer(connectionString));
        return services;
    }
}
