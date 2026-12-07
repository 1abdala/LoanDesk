using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.IntegrationTests.Persistence;

public sealed class LoanApplicationPersistenceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Applicant = new("aminah", UserRole.Applicant);
    private static readonly Actor Officer = new("officer1", UserRole.LoanOfficer);

    private readonly SqliteTestDatabase _database = new();

    private sealed class AlwaysEligible : IEligibilityPolicy
    {
        public static readonly AlwaysEligible Instance = new();
        public IReadOnlyList<string> Check(LoanApplicationDetails details, DateTime submittedAtUtc) => [];
    }

    public void Dispose() => _database.Dispose();

    private static LoanApplication NewSubmittedApplication()
    {
        var details = new LoanApplicationDetails(
            "Kedai Maju Sdn Bhd", "202001012345", new DateOnly(2023, 12, 1), "Retail",
            850_000.50m, 150_000.25m, "Purchase of delivery van", 36);
        var application = LoanApplication.CreateDraft(Applicant, details, Now);
        application.AddDocument("financial-statement.pdf", "a1b2c3.pdf", 1_048_576, Now);
        application.Submit(Applicant, AlwaysEligible.Instance, Now.AddHours(1));
        return application;
    }

    private Task<LoanApplication> LoadAsync(Guid id)
    {
        // A new context has an empty change tracker, so this really reads from the database.
        var context = _database.NewContext();
        return context.LoanApplications
            .Include(a => a.Documents)
            .Include(a => a.AuditEntries)
            .SingleAsync(a => a.Id == id);
    }

    [Fact]
    public async Task Application_with_details_documents_and_audit_survives_a_round_trip()
    {
        var original = NewSubmittedApplication();
        await using (var context = _database.NewContext())
        {
            context.LoanApplications.Add(original);
            await context.SaveChangesAsync();
        }

        var loaded = await LoadAsync(original.Id);

        Assert.Equal(original.Details, loaded.Details); // record equality compares every field
        Assert.Equal(ApplicationStatus.Submitted, loaded.Status);
        Assert.Equal("aminah", loaded.ApplicantId);

        var document = Assert.Single(loaded.Documents);
        Assert.Equal("financial-statement.pdf", document.OriginalFileName);
        Assert.Equal(1_048_576, document.SizeBytes);

        Assert.Equal(
            [LoanAction.Create, LoanAction.Submit],
            loaded.AuditEntries.OrderBy(e => e.OccurredAtUtc).Select(e => e.Action));
        Assert.All(loaded.AuditEntries, e => Assert.Equal(DateTimeKind.Utc, e.OccurredAtUtc.Kind));
        Assert.Equal(DateTimeKind.Utc, loaded.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task Changes_to_a_loaded_application_are_saved_as_inserts_of_new_children()
    {
        var original = NewSubmittedApplication();
        await using (var context = _database.NewContext())
        {
            context.LoanApplications.Add(original);
            await context.SaveChangesAsync();
        }

        // Load, change through domain methods, save - the normal request flow.
        await using (var context = _database.NewContext())
        {
            var application = await context.LoanApplications
                .Include(a => a.Documents)
                .Include(a => a.AuditEntries)
                .SingleAsync(a => a.Id == original.Id);

            application.StartReview(Officer, Now.AddHours(2));
            application.RequestInformation(Officer, "Please upload 2025 audited accounts.", Now.AddHours(3));
            application.AddDocument("audited-accounts-2025.pdf", "d4e5f6.pdf", 2_000_000, Now.AddHours(4));

            // New children have keys set by the domain; EF must still INSERT them (not UPDATE).
            await context.SaveChangesAsync();
        }

        var loaded = await LoadAsync(original.Id);
        Assert.Equal(ApplicationStatus.InfoRequested, loaded.Status);
        Assert.Equal(2, loaded.Documents.Count);
        Assert.Equal(4, loaded.AuditEntries.Count);
        Assert.Equal(
            "Please upload 2025 audited accounts.",
            loaded.AuditEntries.Single(e => e.Action == LoanAction.RequestInfo).Comment);
    }

    [Fact]
    public async Task Enum_values_are_stored_as_readable_text()
    {
        var application = NewSubmittedApplication();
        await using (var context = _database.NewContext())
        {
            context.LoanApplications.Add(application);
            await context.SaveChangesAsync();
        }

        await using var check = _database.NewContext();
        var storedStatus = await check.Database
            .SqlQuery<string>($"SELECT Status AS Value FROM LoanApplications WHERE Id = {application.Id}")
            .SingleAsync();

        Assert.Equal("Submitted", storedStatus);
    }
}
