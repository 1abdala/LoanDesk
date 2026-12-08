using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Dashboard;

public sealed record StatusCount(ApplicationStatus Status, int Count);

/// <summary>
/// US-13. Averages are in days and unrounded (the screen shows one decimal); they are
/// null, shown as "–", when no application has been decided yet (US-13 #3).
/// </summary>
public sealed record DashboardResponse(
    IReadOnlyList<StatusCount> CountsByStatus,
    int TotalExcludingDrafts,
    int DecidedCount,
    double? AverageTotalDays,
    double? AverageBankProcessingDays);

/// <summary>Dashboard figures, aggregated in the database (FR-72).</summary>
public interface IDashboardQueries
{
    Task<DashboardResponse> GetAsync(CancellationToken cancellationToken);
}
