using LoanDesk.Application.Common;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.IntegrationTests.Persistence;

/// <summary>Two officers act on the same application at the same moment.</summary>
public sealed class ConcurrencyTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc);
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private sealed class AlwaysEligible : IEligibilityPolicy
    {
        public IReadOnlyList<string> Check(LoanApplicationDetails details, DateTime submittedAtUtc) => [];
    }

    private async Task<Guid> SubmittedApplicationAsync()
    {
        var details = new LoanApplicationDetails("Kedai Maju Sdn Bhd", "202001012345", new DateOnly(2020, 1, 1),
            "Retail", 850_000m, 150_000m, "Delivery van", 36);
        var application = LoanApplication.CreateDraft(new Actor("aminah", UserRole.Applicant), details, Now);
        application.AddDocument("a.pdf", $"{Guid.NewGuid():N}.pdf", 10, Now);
        application.Submit(new Actor("aminah", UserRole.Applicant), new AlwaysEligible(), Now);
        await using var context = _database.NewContext();
        context.LoanApplications.Add(application);
        await context.SaveChangesAsync();
        return application.Id;
    }

    [Fact]
    public async Task Second_of_two_simultaneous_saves_is_refused()
    {
        var id = await SubmittedApplicationAsync();

        // Both officers load the same version (as two parallel HTTP requests would).
        await using var contextA = _database.NewContext();
        await using var contextB = _database.NewContext();
        var repositoryA = new LoanApplicationRepository(contextA);
        var repositoryB = new LoanApplicationRepository(contextB);
        var seenByA = (await repositoryA.GetAsync(id, CancellationToken.None))!;
        var seenByB = (await repositoryB.GetAsync(id, CancellationToken.None))!;

        // Officer A starts the review and requests information; officer B, unaware, also starts the review.
        seenByA.StartReview(new Actor("officer-a", UserRole.LoanOfficer), Now);
        seenByA.RequestInformation(new Actor("officer-a", UserRole.LoanOfficer), "Need accounts.", Now);
        await repositoryA.SaveChangesAsync(CancellationToken.None);

        seenByB.StartReview(new Actor("officer-b", UserRole.LoanOfficer), Now);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repositoryB.SaveChangesAsync(CancellationToken.None));

        // Officer A's work is intact; officer B's change was not written.
        await using var check = _database.NewContext();
        var stored = await check.LoanApplications.Include(a => a.AuditEntries).SingleAsync(a => a.Id == id);
        Assert.Equal(ApplicationStatus.InfoRequested, stored.Status);
        Assert.DoesNotContain(stored.AuditEntries, e => e.UserId == "officer-b");
    }

    [Fact]
    public async Task Submitted_time_is_stored_and_read_back_as_utc()
    {
        var id = await SubmittedApplicationAsync();

        await using var context = _database.NewContext();
        var stored = await context.LoanApplications.SingleAsync(a => a.Id == id);

        Assert.Equal(Now, stored.SubmittedAtUtc);
        Assert.Equal(DateTimeKind.Utc, stored.SubmittedAtUtc!.Value.Kind); // nullable DateTime uses the converter too
    }
}
