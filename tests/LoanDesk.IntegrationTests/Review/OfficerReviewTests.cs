using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Review;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Review;

/// <summary>US-07, US-08, US-09 and FR-24 through the real API.</summary>
public class OfficerReviewTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private const string BaseUrl = "/api/applications";

    private static async Task<StaffApplicationResponse> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StaffApplicationResponse>(Json.Options))!;
    }

    // ----- Start review (T2) -----

    [Fact]
    public async Task Officer_starts_review_and_the_audit_records_who_did_it()
    {
        var id = await factory.SubmittedApplicationAsync();
        var officerUser = await factory.CreateUserAsync(UserRole.LoanOfficer);
        var officer = await factory.CreateClientAsAsync(officerUser);

        var result = await ReadAsync(await officer.PostAsync($"{BaseUrl}/{id}/start-review", null));

        Assert.Equal(ApplicationStatus.UnderReview, result.Status);
        Assert.Equal([LoanAction.RequestInfo, LoanAction.Recommend], result.AvailableActions);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>();
        var entry = await db.AuditEntries.Where(e => EF.Property<Guid>(e, "LoanApplicationId") == id)
            .OrderByDescending(e => e.OccurredAtUtc).FirstAsync();
        Assert.Equal(LoanAction.StartReview, entry.Action);
        Assert.Equal(officerUser.Id, entry.UserId);
        Assert.Equal(UserRole.LoanOfficer, entry.UserRole);
    }

    [Fact]
    public async Task Starting_a_review_twice_is_a_conflict()
    {
        var id = await factory.SubmittedApplicationAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        var again = await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    // ----- Request information (T3) -----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Request_info_without_comment_is_400_and_changes_nothing(string comment)
    {
        var id = await factory.SubmittedApplicationAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        var response = await officer.PostAsJsonAsync($"{BaseUrl}/{id}/request-info", new { comment });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["A comment is required."], problem!.Errors["Comment"]); // wording from UAT-23
        var unchanged = await ReadAsync(await officer.GetAsync($"{BaseUrl}/{id}"));
        Assert.Equal(ApplicationStatus.UnderReview, unchanged.Status);
    }

    [Fact]
    public async Task Request_info_before_review_has_started_is_a_conflict()
    {
        // UAT-24
        var id = await factory.SubmittedApplicationAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        var response = await officer.PostAsJsonAsync($"{BaseUrl}/{id}/request-info", new { comment = "Need accounts." });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Request_info_moves_the_application_back_to_the_applicant()
    {
        var id = await factory.SubmittedApplicationAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        var result = await ReadAsync(await officer.PostAsJsonAsync($"{BaseUrl}/{id}/request-info",
            new { comment = "Please upload your 2025 audited accounts." }));

        Assert.Equal(ApplicationStatus.InfoRequested, result.Status);
        Assert.Empty(result.AvailableActions); // the applicant acts next
    }

    // ----- Recommend (T5) -----

    [Fact]
    public async Task Recommend_needs_a_recommendation_and_a_comment()
    {
        var id = await factory.SubmittedApplicationAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        var missingBoth = await officer.PostAsJsonAsync($"{BaseUrl}/{id}/recommend", new { });
        var unknownValue = await officer.PostAsJsonAsync($"{BaseUrl}/{id}/recommend", new { recommendation = "Maybe", comment = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, missingBoth.StatusCode);
        var problem = await missingBoth.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Recommendation", problem!.Errors.Keys);
        Assert.Contains("Comment", problem.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, unknownValue.StatusCode);
    }

    [Fact]
    public async Task Recommendation_moves_the_application_to_pending_approval()
    {
        var id = await factory.SubmittedApplicationAsync();
        var officerUser = await factory.CreateUserAsync(UserRole.LoanOfficer);
        var officer = await factory.CreateClientAsAsync(officerUser);
        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);

        var result = await ReadAsync(await officer.PostAsJsonAsync($"{BaseUrl}/{id}/recommend",
            new { recommendation = "Approve", comment = "Healthy cash flow, 3 years of trading history." }));

        Assert.Equal(ApplicationStatus.PendingApproval, result.Status);
        Assert.Equal(Recommendation.Approve, result.Recommendation);
        Assert.Equal(officerUser.Id, result.RecommendedByUserId);
        Assert.Empty(result.AvailableActions); // an officer-only user cannot decide
    }

    // ----- Who may see and do what -----

    [Fact]
    public async Task Drafts_are_invisible_to_staff()
    {
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        var draftId = await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft());
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        Assert.Equal(HttpStatusCode.NotFound, (await officer.GetAsync($"{BaseUrl}/{draftId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await officer.PostAsync($"{BaseUrl}/{draftId}/start-review", null)).StatusCode);
    }

    [Fact]
    public async Task Approver_sees_only_applications_pending_approval()
    {
        var id = await factory.SubmittedApplicationAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);

        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync($"{BaseUrl}/{id}")).StatusCode);

        await officer.PostAsync($"{BaseUrl}/{id}/start-review", null);
        await officer.PostAsJsonAsync($"{BaseUrl}/{id}/recommend", new { recommendation = "Approve", comment = "OK" });

        var seen = await ReadAsync(await approver.GetAsync($"{BaseUrl}/{id}"));
        Assert.Equal([LoanAction.Approve, LoanAction.Reject, LoanAction.ReturnForReview], seen.AvailableActions);
    }

    [Fact]
    public async Task User_with_both_roles_sees_everything_an_officer_sees()
    {
        var id = await factory.SubmittedApplicationAsync();
        var both = await factory.CreateClientAsAsync(UserRole.LoanOfficer, UserRole.Approver);

        var seen = await ReadAsync(await both.GetAsync($"{BaseUrl}/{id}"));

        Assert.Equal([LoanAction.StartReview], seen.AvailableActions);
    }

    [Theory]
    [InlineData(UserRole.Applicant)]
    [InlineData(UserRole.Admin)]
    public async Task Non_staff_get_403_on_staff_endpoints(UserRole role)
    {
        var id = await factory.SubmittedApplicationAsync();
        var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{BaseUrl}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{BaseUrl}/review-queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"{BaseUrl}/{id}/start-review", null)).StatusCode);
    }

    [Fact]
    public async Task Approver_cannot_use_officer_actions_or_the_review_queue()
    {
        // UAT-39 (the other direction): role checks on each action, not only on reading.
        var id = await factory.SubmittedApplicationAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);

        Assert.Equal(HttpStatusCode.Forbidden, (await approver.PostAsync($"{BaseUrl}/{id}/start-review", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.GetAsync($"{BaseUrl}/review-queue")).StatusCode);
    }

    // ----- Documents (FR-24) -----

    [Fact]
    public async Task Officer_downloads_the_applicants_document()
    {
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        var id = await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft());
        var pdf = DocumentApi.Pdf(4_096);
        pdf[^1] = 7;
        await DocumentApi.UploadAsync(applicant, id, "financial-statement.pdf", pdf);
        await applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { });
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var details = await ReadAsync(await officer.GetAsync($"{BaseUrl}/{id}"));

        var download = await officer.GetAsync($"{BaseUrl}/{id}/documents/{details.Documents.Single().Id}");

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(pdf, await download.Content.ReadAsByteArrayAsync());
    }
}
