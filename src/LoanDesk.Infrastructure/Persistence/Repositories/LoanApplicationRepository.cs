using LoanDesk.Application.Common;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Infrastructure.Persistence.Repositories;

internal sealed class LoanApplicationRepository(LoanDeskDbContext db) : ILoanApplicationRepository
{
    public Task<LoanApplication?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.LoanApplications
            .Include(a => a.Documents)
            .Include(a => a.AuditEntries)
            .AsSplitQuery() // two child collections: separate queries avoid a row explosion
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<LoanApplicationSummary>> ListForApplicantAsync(
        string applicantId, CancellationToken cancellationToken) =>
        await db.LoanApplications
            .AsNoTracking() // read-only list: no change tracking needed
            .Where(a => a.ApplicantId == applicantId)
            .OrderByDescending(a => a.LastUpdatedAtUtc)
            .Select(a => new LoanApplicationSummary(
                a.Id, a.Details.CompanyName, a.Details.RequestedAmount, a.Status, a.LastUpdatedAtUtc))
            .ToListAsync(cancellationToken);

    public void Add(LoanApplication application) => db.LoanApplications.Add(application);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException e)
        {
            // Translated here so the Application and Api layers do not depend on EF Core types.
            throw new ConcurrencyConflictException(e);
        }
    }
}
