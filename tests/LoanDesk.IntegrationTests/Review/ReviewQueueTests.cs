using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Common;
using LoanDesk.Application.Review;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.IntegrationTests.Infrastructure;

namespace LoanDesk.IntegrationTests.Review;

/// <summary>
/// US-07 / FR-20 / NFR-21. Each test uses its own unusual amount and filters on it,
/// so applications created by other tests in the shared database do not interfere.
/// </summary>
public class ReviewQueueTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private static string Queue(decimal amount, string extra = "") =>
        FormattableString.Invariant($"/api/applications/review-queue?minAmount={amount}&maxAmount={amount}{extra}");

    private static async Task<PagedResult<ReviewQueueItem>> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<ReviewQueueItem>>(Json.Options))!;
    }

    [Fact]
    public async Task Queue_lists_submitted_applications_oldest_first_and_never_drafts()
    {
        const decimal amount = 111_111.11m;
        var first = await factory.SubmittedApplicationAsync(amount);
        var second = await factory.SubmittedApplicationAsync(amount);
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft(amount)); // a draft
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var queue = await GetAsync(officer, Queue(amount));

        Assert.Equal([first, second], queue.Items.Select(i => i.Id));
        Assert.Equal(2, queue.TotalCount);
    }

    [Fact]
    public async Task Status_filter_returns_only_that_status()
    {
        const decimal amount = 222_222.22m;
        var reviewed = await factory.SubmittedApplicationAsync(amount);
        var waiting = await factory.SubmittedApplicationAsync(amount);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        await officer.PostAsync($"/api/applications/{reviewed}/start-review", null);

        var submittedOnly = await GetAsync(officer, Queue(amount, "&status=Submitted"));
        var underReview = await GetAsync(officer, Queue(amount, "&status=UnderReview"));

        Assert.Equal([waiting], submittedOnly.Items.Select(i => i.Id));
        Assert.Equal([reviewed], underReview.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Amount_range_includes_both_limits()
    {
        var atMin = await factory.SubmittedApplicationAsync(333_000m);
        var atMax = await factory.SubmittedApplicationAsync(333_999m);
        var below = await factory.SubmittedApplicationAsync(332_999.99m);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var queue = await GetAsync(officer, "/api/applications/review-queue?minAmount=333000&maxAmount=333999");

        Assert.Equal([atMin, atMax], queue.Items.Select(i => i.Id));
        Assert.DoesNotContain(below, queue.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Submission_date_filter_uses_malaysian_dates()
    {
        const decimal amount = 444_444.44m;
        var id = await factory.SubmittedApplicationAsync(amount);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var today = BusinessClock.MalaysiaDate(DateTime.UtcNow);
        string Day(DateOnly d) => d.ToString("yyyy-MM-dd");

        var todayOnly = await GetAsync(officer, Queue(amount, $"&submittedFrom={Day(today)}&submittedTo={Day(today)}"));
        var tomorrow = await GetAsync(officer, Queue(amount, $"&submittedFrom={Day(today.AddDays(1))}"));

        Assert.Equal([id], todayOnly.Items.Select(i => i.Id));
        Assert.Empty(tomorrow.Items);
    }

    [Fact]
    public async Task Queue_is_paged()
    {
        const decimal amount = 555_555.55m;
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++) ids.Add(await factory.SubmittedApplicationAsync(amount));
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var page1 = await GetAsync(officer, Queue(amount, "&pageSize=2&page=1"));
        var page2 = await GetAsync(officer, Queue(amount, "&pageSize=2&page=2"));

        Assert.Equal(ids[..2], page1.Items.Select(i => i.Id));
        Assert.Equal([ids[2]], page2.Items.Select(i => i.Id));
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
    }

    [Theory]
    [InlineData("?status=Draft")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=0")]
    [InlineData("?minAmount=500&maxAmount=100")]
    [InlineData("?status=NotAStatus")]
    public async Task Invalid_filters_are_rejected_with_400(string query)
    {
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var response = await officer.GetAsync("/api/applications/review-queue" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Default_page_size_is_20()
    {
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var queue = await GetAsync(officer, "/api/applications/review-queue");

        Assert.Equal(20, queue.PageSize);
        Assert.Equal(1, queue.Page);
    }
}
