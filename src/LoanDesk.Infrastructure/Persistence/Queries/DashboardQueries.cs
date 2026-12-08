using LoanDesk.Application.Dashboard;
using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Infrastructure.Persistence.Queries;

/// <summary>
/// US-13 / FR-72: two aggregate queries, each returning a handful of numbers.
/// No application rows are loaded into memory.
/// </summary>
internal sealed class DashboardQueries(LoanDeskDbContext db) : IDashboardQueries
{
    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        // SELECT Status, COUNT(*) ... WHERE Status <> 'Draft' GROUP BY Status
        var counts = await db.LoanApplications.AsNoTracking()
            .Where(a => a.Status != ApplicationStatus.Draft)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

        // SELECT COUNT(*), AVG(TotalProcessingDays), AVG(BankProcessingDays) ... WHERE DecidedAtUtc IS NOT NULL
        // Grouping by a constant gives one row with all three aggregates, or no row if nothing is decided.
        var averages = await db.LoanApplications.AsNoTracking()
            .Where(a => a.DecidedAtUtc != null)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Total = g.Average(a => a.TotalProcessingDays),
                Bank = g.Average(a => a.BankProcessingDays),
            })
            .SingleOrDefaultAsync(cancellationToken);

        // Every status after Draft, in workflow order, including those with zero applications.
        var byStatus = Enum.GetValues<ApplicationStatus>()
            .Where(s => s != ApplicationStatus.Draft)
            .Select(s => new StatusCount(s, counts.GetValueOrDefault(s)))
            .ToList();

        return new DashboardResponse(
            byStatus,
            byStatus.Sum(c => c.Count),
            averages?.Count ?? 0,
            averages?.Total,
            averages?.Bank);
    }
}
