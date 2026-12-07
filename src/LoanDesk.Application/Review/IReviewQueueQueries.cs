namespace LoanDesk.Application.Review;

/// <summary>Read-only queries for staff lists; implemented with EF Core projections in Infrastructure.</summary>
public interface IReviewQueueQueries
{
    Task<PagedResult<ReviewQueueItem>> GetReviewQueueAsync(ReviewQueueFilter filter, CancellationToken cancellationToken);
}
