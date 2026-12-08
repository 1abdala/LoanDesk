using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Review;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Review;

/// <summary>US-10, US-11 and the four-eyes rule (A-04) through the real API. UAT-27 to UAT-31.</summary>
public class ApproverDecisionTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private const string BaseUrl = "/api/applications";
    private const string FourEyesMessage = "The user who recommended an application cannot make the final decision.";

    private static async Task<StaffApplicationResponse> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StaffApplicationResponse>(Json.Options))!;
    }

    private async Task<List<AuditEntry>> AuditAsync(Guid id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>();
        return await db.AuditEntries.Where(e => EF.Property<Guid>(e, "LoanApplicationId") == id)
            .OrderBy(e => e.OccurredAtUtc).ToListAsync();
    }

    private static async Task<List<Guid>> ApprovalQueueIdsAsync(HttpClient client)
    {
        var response = await client.GetAsync($"{BaseUrl}/approval-queue?pageSize=100");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResult<ReviewQueueItem>>(Json.Options);
        Assert.All(page!.Items, item => Assert.Equal(ApplicationStatus.PendingApproval, item.Status));
        Assert.All(page.Items, item => Assert.NotNull(item.Recommendation));
        return page.Items.Select(i => i.Id).ToList();
    }

    // ----- Approval queue (UAT-27) -----

    [Fact]
    public async Task Approval_queue_lists_only_applications_pending_approval()
    {
        var pending = await factory.PendingApprovalAsync();
        var submitted = await factory.SubmittedApplicationAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var ids = await ApprovalQueueIdsAsync(approver);

        Assert.Contains(pending, ids);
        Assert.DoesNotContain(submitted, ids);
    }

    [Theory]
    [InlineData(UserRole.LoanOfficer)]
    [InlineData(UserRole.Applicant)]
    [InlineData(UserRole.Admin)]
    public async Task Only_approvers_can_open_the_approval_queue(UserRole role)
    {
        var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{BaseUrl}/approval-queue")).StatusCode);
    }

    [Fact]
    public async Task Approval_queue_rejects_an_invalid_page_size()
    {
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var response = await approver.GetAsync($"{BaseUrl}/approval-queue?pageSize=101");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ----- Approve and reject (UAT-30, UAT-31) -----

    [Theory]
    [InlineData("approve", "")]
    [InlineData("approve", "   ")]
    [InlineData("reject", "")]
    public async Task Decision_without_reason_is_400_and_changes_nothing(string action, string reason)
    {
        var id = await factory.PendingApprovalAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var response = await approver.PostAsJsonAsync($"{BaseUrl}/{id}/{action}", new { reason });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["A reason is required."], problem!.Errors["Reason"]); // wording from UAT-30
        var unchanged = await ReadAsync(await approver.GetAsync($"{BaseUrl}/{id}"));
        Assert.Equal(ApplicationStatus.PendingApproval, unchanged.Status);
    }

    [Fact]
    public async Task Approver_approves_and_the_audit_records_the_reason()
    {
        var id = await factory.PendingApprovalAsync();
        var approverUser = await factory.CreateUserAsync(UserRole.Approver);
        var approver = await factory.CreateClientAsAsync(approverUser);

        var result = await ReadAsync(await approver.PostAsJsonAsync(
            $"{BaseUrl}/{id}/approve", new { reason = "Meets credit policy; recommended by officer." }));

        Assert.Equal(ApplicationStatus.Approved, result.Status);
        var last = (await AuditAsync(id))[^1];
        Assert.Equal(LoanAction.Approve, last.Action);
        Assert.Equal(ApplicationStatus.PendingApproval, last.FromStatus);
        Assert.Equal(ApplicationStatus.Approved, last.ToStatus);
        Assert.Equal(approverUser.Id, last.UserId);
        Assert.Equal(UserRole.Approver, last.UserRole);
        Assert.Equal("Meets credit policy; recommended by officer.", last.Comment);
    }

    [Fact]
    public async Task Approver_rejects_a_recommended_rejection()
    {
        var id = await factory.PendingApprovalAsync(recommendation: "Reject");
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var result = await ReadAsync(await approver.PostAsJsonAsync(
            $"{BaseUrl}/{id}/reject", new { reason = "Exposure exceeds 100% of annual revenue." }));

        Assert.Equal(ApplicationStatus.Rejected, result.Status);
        Assert.Equal(LoanAction.Reject, (await AuditAsync(id))[^1].Action);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task A_decided_application_has_no_further_actions(string decision)
    {
        var id = await factory.PendingApprovalAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        var both = await factory.CreateClientAsAsync(UserRole.LoanOfficer, UserRole.Approver);
        await approver.PostAsJsonAsync($"{BaseUrl}/{id}/{decision}", new { reason = "Decided." });

        // The deciding approver still sees it, read-only; nobody can act on it again (409).
        Assert.Empty((await ReadAsync(await approver.GetAsync($"{BaseUrl}/{id}"))).AvailableActions);
        var seen = await ReadAsync(await both.GetAsync($"{BaseUrl}/{id}"));
        Assert.Empty(seen.AvailableActions);
        var again = await both.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "Again." });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Approver_keeps_read_only_access_to_their_own_decisions_only(string decision)
    {
        var id = await factory.PendingApprovalAsync();
        var decider = await factory.CreateClientAsAsync(UserRole.Approver);
        var otherApprover = await factory.CreateClientAsAsync(UserRole.Approver);
        await ReadAsync(await decider.PostAsJsonAsync($"{BaseUrl}/{id}/{decision}", new { reason = "Decided." }));

        // FR-30 / UAT-30: the decider can open the details and the timeline, with no actions.
        var seen = await ReadAsync(await decider.GetAsync($"{BaseUrl}/{id}"));
        Assert.Empty(seen.AvailableActions);
        var timeline = await decider.GetFromJsonAsync<List<StaffTimelineEntry>>($"{BaseUrl}/{id}/timeline", Json.Options);
        Assert.Equal("Decided.", timeline![0].Comment);
        Assert.DoesNotContain(id, await ApprovalQueueIdsAsync(decider));

        // Another approver did not decide it, so for them it does not exist.
        Assert.Equal(HttpStatusCode.NotFound, (await otherApprover.GetAsync($"{BaseUrl}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherApprover.GetAsync($"{BaseUrl}/{id}/timeline")).StatusCode);
    }

    // ----- Four-eyes rule (UAT-29) -----

    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task Recommender_with_both_roles_cannot_decide(string decision)
    {
        var both = await factory.CreateClientAsAsync(UserRole.LoanOfficer, UserRole.Approver);
        var id = await factory.PendingApprovalAsync(officer: both);
        var entriesBefore = (await AuditAsync(id)).Count;

        var response = await both.PostAsJsonAsync($"{BaseUrl}/{id}/{decision}", new { reason = "Test" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(FourEyesMessage, problem!.Title);
        var unchanged = await ReadAsync(await both.GetAsync($"{BaseUrl}/{id}"));
        Assert.Equal(ApplicationStatus.PendingApproval, unchanged.Status);
        Assert.Equal(entriesBefore, (await AuditAsync(id)).Count); // UAT-33: a refused attempt leaves no entry
    }

    [Fact]
    public async Task Recommender_cannot_return_their_own_recommendation()
    {
        var both = await factory.CreateClientAsAsync(UserRole.LoanOfficer, UserRole.Approver);
        var id = await factory.PendingApprovalAsync(officer: both);
        var entriesBefore = (await AuditAsync(id)).Count;

        var response = await both.PostAsJsonAsync($"{BaseUrl}/{id}/return-for-review", new { comment = "Second thoughts." });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("The user who recommended an application cannot return it for review.", problem!.Title);
        Assert.Equal(ApplicationStatus.PendingApproval, (await ReadAsync(await both.GetAsync($"{BaseUrl}/{id}"))).Status);
        Assert.Equal(entriesBefore, (await AuditAsync(id)).Count);
    }

    [Fact]
    public async Task Recommender_is_not_offered_any_approver_action_but_another_approver_is()
    {
        var both = await factory.CreateClientAsAsync(UserRole.LoanOfficer, UserRole.Approver);
        var id = await factory.PendingApprovalAsync(officer: both);
        var otherApprover = await factory.CreateClientAsAsync(UserRole.Approver);

        var asRecommender = await ReadAsync(await both.GetAsync($"{BaseUrl}/{id}"));
        var asOther = await ReadAsync(await otherApprover.GetAsync($"{BaseUrl}/{id}"));

        Assert.Empty(asRecommender.AvailableActions);
        Assert.Equal([LoanAction.Approve, LoanAction.Reject, LoanAction.ReturnForReview], asOther.AvailableActions);
        var approved = await ReadAsync(await otherApprover.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "Second pair of eyes." }));
        Assert.Equal(ApplicationStatus.Approved, approved.Status);
    }

    [Fact]
    public async Task Four_eyes_applies_to_the_latest_recommendation()
    {
        // A recommends, the approver returns it, B recommends again: A may now decide or return, B may not.
        var userA = await factory.CreateUserAsync(UserRole.LoanOfficer, UserRole.Approver);
        var userB = await factory.CreateUserAsync(UserRole.LoanOfficer, UserRole.Approver);
        var a = await factory.CreateClientAsAsync(userA);
        var b = await factory.CreateClientAsAsync(userB);
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        var id = await factory.PendingApprovalAsync(officer: a);
        await approver.PostAsJsonAsync($"{BaseUrl}/{id}/return-for-review", new { comment = "Please check the quotation." });
        await b.PostAsJsonAsync($"{BaseUrl}/{id}/recommend", new { recommendation = "Approve", comment = "Quotation verified." });

        var byB = await b.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "Test" });
        var returnByB = await b.PostAsJsonAsync($"{BaseUrl}/{id}/return-for-review", new { comment = "Test" });
        var byA = await a.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "Reviewed B's recommendation." });

        Assert.Equal(HttpStatusCode.Conflict, byB.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, returnByB.StatusCode);
        Assert.Equal(ApplicationStatus.Approved, (await ReadAsync(byA)).Status);
    }

    // ----- Return for review (UAT-28) -----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Return_without_comment_is_400_and_changes_nothing(string comment)
    {
        var id = await factory.PendingApprovalAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var response = await approver.PostAsJsonAsync($"{BaseUrl}/{id}/return-for-review", new { comment });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["A comment is required."], problem!.Errors["Comment"]); // wording from UAT-28
        Assert.Equal(ApplicationStatus.PendingApproval, (await ReadAsync(await approver.GetAsync($"{BaseUrl}/{id}"))).Status);
    }

    [Fact]
    public async Task Return_sends_it_back_to_the_officer_and_clears_the_recommendation()
    {
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var id = await factory.PendingApprovalAsync(officer: officer);
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var returned = await ReadAsync(await approver.PostAsJsonAsync(
            $"{BaseUrl}/{id}/return-for-review", new { comment = "Please confirm the van quotation is attached." }));

        Assert.Equal(ApplicationStatus.UnderReview, returned.Status);
        Assert.Null(returned.Recommendation);
        Assert.Null(returned.RecommendedByUserId);
        Assert.Empty(returned.AvailableActions); // the approver has nothing to do until it is recommended again
        Assert.DoesNotContain(id, await ApprovalQueueIdsAsync(approver));
        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync($"{BaseUrl}/{id}")).StatusCode);

        var seenByOfficer = await ReadAsync(await officer.GetAsync($"{BaseUrl}/{id}"));
        Assert.Equal([LoanAction.RequestInfo, LoanAction.Recommend], seenByOfficer.AvailableActions);
        var last = (await AuditAsync(id))[^1];
        Assert.Equal(LoanAction.ReturnForReview, last.Action);
        Assert.Equal("Please confirm the van quotation is attached.", last.Comment);
    }

    // ----- Role checks on each action (UAT-39) -----

    [Theory]
    [InlineData(UserRole.LoanOfficer)]
    [InlineData(UserRole.Applicant)]
    [InlineData(UserRole.Admin)]
    public async Task Only_approvers_can_decide_or_return(UserRole role)
    {
        var id = await factory.PendingApprovalAsync();
        var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{BaseUrl}/{id}/reject", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"{BaseUrl}/{id}/return-for-review", new { comment = "x" })).StatusCode);
    }

    [Fact]
    public async Task Approver_cannot_decide_an_application_that_is_not_pending_approval()
    {
        // Under Review is invisible to an approver-only user, so the answer is 404, not 409.
        var id = await factory.SubmittedApplicationAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        var response = await approver.PostAsJsonAsync($"{BaseUrl}/{id}/approve", new { reason = "Too early." });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
