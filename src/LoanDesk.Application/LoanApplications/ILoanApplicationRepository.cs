using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.LoanApplications;

/// <summary>
/// Loads and saves whole LoanApplication aggregates. Defined here, implemented
/// with EF Core in Infrastructure, so this layer does not depend on the database.
/// </summary>
public interface ILoanApplicationRepository
{
    /// <summary>Loads the application with its documents and audit entries, or null.</summary>
    Task<LoanApplication?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<LoanApplicationSummary>> ListForApplicantAsync(string applicantId, CancellationToken cancellationToken);

    void Add(LoanApplication application);

    /// <summary>Saves all changes of this request in one database transaction.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
