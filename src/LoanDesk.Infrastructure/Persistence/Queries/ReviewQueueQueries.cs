using LoanDesk.Application.Common;
using LoanDesk.Application.Review;
using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Infrastructure.Persistence.Queries;

/// <summary>
/// The officer review queue as one SQL query: filters, a COUNT for paging and a
/// projection to the columns the list needs. No tracking - nothing is changed here.
/// </summary>
internal sealed class ReviewQueueQueries(LoanDeskDbContext db) : IReviewQueueQueries
{
    public async Task<PagedResult<ReviewQueueItem>> GetReviewQueueAsync(ReviewQueueFilter filter, CancellationToken cancellationToken)
    {
        // Drafts are never visible to staff (US-07 #1).
        var query = db.LoanApplications.AsNoTracking().Where(a => a.Status != ApplicationStatus.Draft);

        // Each filter is added only when given; EF turns them into one parameterised WHERE clause.
        if (filter.Status is { } status)
            query = query.Where(a => a.Status == status);
        if (filter.MinAmount is { } min)
            query = query.Where(a => a.Details.RequestedAmount >= min);
        if (filter.MaxAmount is { } max)
            query = query.Where(a => a.Details.RequestedAmount <= max);
        if (filter.SubmittedFrom is { } from)
        {
            var fromUtc = BusinessClock.StartOfMalaysianDayUtc(from);
            query = query.Where(a => a.SubmittedAtUtc >= fromUtc);
        }
        if (filter.SubmittedTo is { } to)
        {
            var beforeUtc = BusinessClock.StartOfMalaysianDayUtc(to.AddDays(1)); // whole "to" day included
            query = query.Where(a => a.SubmittedAtUtc < beforeUtc);
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(a => a.SubmittedAtUtc).ThenBy(a => a.Id) // oldest first; Id makes the order stable for paging
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(a => new ReviewQueueItem(
                a.Id, a.Details.CompanyName, a.Details.RequestedAmount, a.Details.TenureMonths,
                a.Status, a.Recommendation, a.SubmittedAtUtc, a.LastUpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReviewQueueItem>(items, filter.Page, filter.PageSize, total);
    }
}
