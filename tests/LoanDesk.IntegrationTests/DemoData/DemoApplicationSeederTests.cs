using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Review;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.DemoData;
using LoanDesk.Infrastructure.Identity;
using LoanDesk.Infrastructure.Persistence;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.DemoData;

/// <summary>
/// The seeded demo data is what UAT-35's expected dashboard values are calculated from,
/// so its shape and timings are tested. Uses its own database (class fixture).
/// </summary>
public class DemoApplicationSeederTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>().SeedAsync(TestUsers.Password);
        await scope.ServiceProvider.GetRequiredService<DemoApplicationSeeder>().SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<List<LoanApplication>> LoadAllAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>();
        return await db.LoanApplications.Include(a => a.AuditEntries).Include(a => a.Documents)
            .AsSplitQuery().AsNoTracking().ToListAsync();
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByEmailAsync(email);
        return await factory.CreateClientAsAsync(new TestUser(user!.Id, email, TestUsers.Password));
    }

    [Fact]
    public async Task Every_status_is_represented()
    {
        var counts = (await LoadAllAsync()).GroupBy(a => a.Status).ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(new Dictionary<ApplicationStatus, int>
        {
            [ApplicationStatus.Draft] = 1,
            [ApplicationStatus.Submitted] = 1,
            [ApplicationStatus.UnderReview] = 1,
            [ApplicationStatus.InfoRequested] = 1,
            [ApplicationStatus.PendingApproval] = 2,
            [ApplicationStatus.Approved] = 2,
            [ApplicationStatus.Rejected] = 2,
        }, counts);
    }

    [Fact]
    public async Task Seeding_twice_creates_nothing_new()
    {
        var before = (await LoadAllAsync()).Count;

        await InitializeAsync();

        Assert.Equal(before, (await LoadAllAsync()).Count);
    }

    [Fact]
    public async Task Delivery_van_follows_the_eight_entry_path_of_US_12()
    {
        var van = (await LoadAllAsync()).Single(a => a.Details.Purpose == "Delivery van for the Shah Alam branch");

        Assert.Equal(ApplicationStatus.Approved, van.Status);
        Assert.Equal(
            [LoanAction.Create, LoanAction.Submit, LoanAction.StartReview, LoanAction.RequestInfo,
             LoanAction.Resubmit, LoanAction.StartReview, LoanAction.Recommend, LoanAction.Approve],
            van.AuditEntries.OrderBy(e => e.OccurredAtUtc).Select(e => e.Action));
    }

    [Fact]
    public async Task Decided_applications_give_the_UAT_35_dashboard_values()
    {
        var decided = (await LoadAllAsync())
            .Where(a => a.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected)
            .ToDictionary(a => a.Details.Purpose!, Timings);

        // Definitions from process-flow.md: total = decision - first submission;
        // bank processing = total - time spent in Info Requested.
        Assert.Equal(new Dictionary<string, (double, double)>
        {
            ["Delivery van for the Shah Alam branch"] = (5, 2), // the worked example in process-flow.md
            ["CNC milling machine"] = (4, 4),
            ["Factory extension"] = (6, 6),
            ["Working capital for festive season stock"] = (9, 6),
        }, decided);
        Assert.Equal(6.0, decided.Values.Average(t => t.Item1));
        Assert.Equal(4.5, decided.Values.Average(t => t.Item2));
    }

    private static (double TotalDays, double BankDays) Timings(LoanApplication application)
    {
        var entries = application.AuditEntries.OrderBy(e => e.OccurredAtUtc).ToList();
        var firstSubmit = entries.First(e => e.Action == LoanAction.Submit).OccurredAtUtc;
        var decision = entries.Last().OccurredAtUtc;

        var waiting = TimeSpan.Zero;
        DateTime? infoRequestedAt = null;
        foreach (var entry in entries)
        {
            if (entry.ToStatus == ApplicationStatus.InfoRequested) infoRequestedAt = entry.OccurredAtUtc;
            else if (infoRequestedAt is { } since)
            {
                waiting += entry.OccurredAtUtc - since;
                infoRequestedAt = null;
            }
        }

        var total = decision - firstSubmit;
        return (total.TotalDays, (total - waiting).TotalDays);
    }

    [Fact]
    public async Task Seeded_history_is_in_the_past_and_in_order()
    {
        foreach (var application in await LoadAllAsync())
        {
            var times = application.AuditEntries.OrderBy(e => e.OccurredAtUtc).Select(e => e.OccurredAtUtc).ToList();
            Assert.All(times, t => Assert.True(t < DateTime.UtcNow));
            Assert.Equal(times.Count, times.Distinct().Count()); // no two steps at the same moment
            Assert.Equal(application.CreatedAtUtc, times[0]);
            Assert.Equal(times[^1], application.LastUpdatedAtUtc);
        }
    }

    [Fact]
    public async Task Recommender_with_both_roles_has_no_actions_on_the_seeded_cold_room()
    {
        var coldRoom = (await LoadAllAsync()).Single(a => a.Details.Purpose == "Cold room for fresh produce");
        var officerApprover = await LoginAsync("officerapprover@loandesk.demo");
        var approver = await LoginAsync("approver1@loandesk.demo");

        var asRecommender = await officerApprover.GetFromJsonAsync<StaffApplicationResponse>($"/api/applications/{coldRoom.Id}", Json.Options);
        var asApprover = await approver.GetFromJsonAsync<StaffApplicationResponse>($"/api/applications/{coldRoom.Id}", Json.Options);

        Assert.Empty(asRecommender!.AvailableActions);
        Assert.Equal([LoanAction.Approve, LoanAction.Reject, LoanAction.ReturnForReview], asApprover!.AvailableActions);
    }

    [Fact]
    public async Task Seeded_documents_are_real_pdfs_staff_can_open()
    {
        var van = (await LoadAllAsync()).Single(a => a.Details.Purpose == "Delivery van for the Shah Alam branch");
        var officer = await LoginAsync("officer1@loandesk.demo");

        Assert.Equal(2, van.Documents.Count);
        foreach (var document in van.Documents)
        {
            var response = await officer.GetAsync($"/api/applications/{van.Id}/documents/{document.Id}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-"u8.ToArray(), bytes[..5]);
            Assert.Equal(document.SizeBytes, bytes.Length);
        }
    }
}
