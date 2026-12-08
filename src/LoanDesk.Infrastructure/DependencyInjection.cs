using LoanDesk.Application.Common;
using LoanDesk.Application.Dashboard;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Application.Review;
using LoanDesk.Infrastructure.DemoData;
using LoanDesk.Infrastructure.Identity;
using LoanDesk.Infrastructure.Persistence;
using LoanDesk.Infrastructure.Persistence.Queries;
using LoanDesk.Infrastructure.Persistence.Repositories;
using LoanDesk.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers database access and file storage. Identity itself is
    /// registered in LoanDesk.Api/Auth, because login is a web concern.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string documentStorageRoot)
    {
        // Scoped lifetime: one DbContext per HTTP request.
        // Retry transient SQL errors, e.g. 40613 while a paused serverless database resumes.
        // Safe because the code uses no explicit transactions (each SaveChanges is one unit).
        services.AddDbContext<LoanDeskDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddScoped<ILoanApplicationRepository, LoanApplicationRepository>();
        services.AddScoped<IReviewQueueQueries, ReviewQueueQueries>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddSingleton<IDocumentStorage>(new LocalDiskDocumentStorage(documentStorageRoot));
        services.AddScoped<DemoUserSeeder>();
        services.AddScoped<DemoApplicationSeeder>();

        return services;
    }
}
