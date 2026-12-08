using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.IntegrationTests.Infrastructure;

namespace LoanDesk.IntegrationTests.Timeline;

/// <summary>US-12 (staff audit trail) and US-05 / A-16 (filtered applicant timeline). UAT-32, UAT-33, UAT-40.</summary>
public class TimelineTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    // Texts from the UAT script: the internal ones must never reach the applicant.
    private const string InfoRequest = "Please upload your 2025 audited accounts.";
    private const string ResubmitComment = "Audited accounts uploaded.";
    private const string RecommendComment = "Healthy cash flow, 3 years of trading history.";
    private const string ReturnComment = "Please confirm the van quotation is attached.";
    private const string SecondRecommendComment = "Quotation verified.";
    private const string ApproveReason = "Meets credit policy; recommended by officer.";
    private const string RejectReason = "Exposure exceeds 100% of annual revenue.";

    private sealed record Journey(
        Guid Id, HttpClient Applicant, HttpClient Officer, HttpClient Approver,
        TestUser ApplicantUser, TestUser OfficerUser, TestUser ApproverUser);

    /// <summary>App A of the UAT script: info request, resubmission, a return for review, then approval (10 entries).</summary>
    private async Task<Journey> AppAJourneyAsync()
    {
        var applicantUser = await factory.CreateUserAsync(UserRole.Applicant);
        var officerUser = await factory.CreateUserAsync(UserRole.LoanOfficer);
        var approverUser = await factory.CreateUserAsync(UserRole.Approver);
        var applicant = await factory.CreateClientAsAsync(applicantUser);
        var officer = await factory.CreateClientAsAsync(officerUser);
        var approver = await factory.CreateClientAsAsync(approverUser);

        var id = await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft());
        await DocumentApi.UploadPdfAsync(applicant, id);
        await Ok(applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { }));
        await Ok(officer.PostAsync($"/api/applications/{id}/start-review", null));
        await Ok(officer.PostAsJsonAsync($"/api/applications/{id}/request-info", new { comment = InfoRequest }));
        await Ok(applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { comment = ResubmitComment }));
        await Ok(officer.PostAsync($"/api/applications/{id}/start-review", null));
        await Ok(officer.PostAsJsonAsync($"/api/applications/{id}/recommend", new { recommendation = "Approve", comment = RecommendComment }));
        await Ok(approver.PostAsJsonAsync($"/api/applications/{id}/return-for-review", new { comment = ReturnComment }));
        await Ok(officer.PostAsJsonAsync($"/api/applications/{id}/recommend", new { recommendation = "Approve", comment = SecondRecommendComment }));
        await Ok(approver.PostAsJsonAsync($"/api/applications/{id}/approve", new { reason = ApproveReason }));

        return new Journey(id, applicant, officer, approver, applicantUser, officerUser, approverUser);
    }

    private static async Task Ok(Task<HttpResponseMessage> call) => (await call).EnsureSuccessStatusCode();

    // ----- Staff (US-12) -----

    [Fact]
    public async Task Staff_see_every_entry_newest_first_with_who_and_why()
    {
        var j = await AppAJourneyAsync();

        var timeline = (await j.Officer.GetFromJsonAsync<List<StaffTimelineEntry>>($"/api/applications/{j.Id}/timeline", Json.Options))!;

        // UAT-32, oldest to newest: Created, Submitted, Under Review, Info Requested, Submitted,
        // Under Review, Pending Approval, Under Review (returned), Pending Approval, Approved.
        Assert.Equal(
            [ApplicationStatus.Draft, ApplicationStatus.Submitted, ApplicationStatus.UnderReview, ApplicationStatus.InfoRequested,
             ApplicationStatus.Submitted, ApplicationStatus.UnderReview, ApplicationStatus.PendingApproval,
             ApplicationStatus.UnderReview, ApplicationStatus.PendingApproval, ApplicationStatus.Approved],
            timeline.AsEnumerable().Reverse().Select(e => e.ToStatus));
        Assert.True(timeline.Zip(timeline.Skip(1)).All(p => p.First.OccurredAtUtc >= p.Second.OccurredAtUtc), "newest first");

        var approval = timeline[0];
        Assert.Equal(LoanAction.Approve, approval.Action);
        Assert.Equal(ApplicationStatus.PendingApproval, approval.FromStatus);
        Assert.Equal(j.ApproverUser.Email, approval.UserEmail);
        Assert.Equal(UserRole.Approver, approval.UserRole);
        Assert.Equal(ApproveReason, approval.Comment);

        var recommendation = timeline.Single(e => e.Comment == RecommendComment);
        Assert.Equal(Recommendation.Approve, recommendation.Recommendation);
        Assert.Equal(j.OfficerUser.Email, recommendation.UserEmail);
        Assert.Equal(UserRole.LoanOfficer, recommendation.UserRole);
        Assert.Equal(DateTimeKind.Utc, approval.OccurredAtUtc.Kind); // shown as MYT by the UI (A-13)
    }

    [Fact]
    public async Task A_refused_action_adds_no_timeline_entry()
    {
        // UAT-33
        var id = await factory.PendingApprovalAsync();
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var before = await officer.GetFromJsonAsync<List<StaffTimelineEntry>>($"/api/applications/{id}/timeline", Json.Options);

        var refused = await officer.PostAsync($"/api/applications/{id}/start-review", null);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var after = await officer.GetFromJsonAsync<List<StaffTimelineEntry>>($"/api/applications/{id}/timeline", Json.Options);
        Assert.Equal(before!.Count, after!.Count);
    }

    [Fact]
    public async Task Staff_timeline_follows_the_same_visibility_rules()
    {
        var submitted = await factory.SubmittedApplicationAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);

        Assert.Equal(HttpStatusCode.NotFound, (await approver.GetAsync($"/api/applications/{submitted}/timeline")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await applicant.GetAsync($"/api/applications/{submitted}/timeline")).StatusCode);
    }

    // ----- Applicant (US-05, A-16) -----

    [Fact]
    public async Task Applicant_sees_status_changes_and_messages_meant_for_them_only()
    {
        var j = await AppAJourneyAsync();

        var response = await j.Applicant.GetAsync($"/api/my/applications/{j.Id}/timeline");
        var raw = await response.Content.ReadAsStringAsync();
        var timeline = System.Text.Json.JsonSerializer.Deserialize<List<ApplicantTimelineEntry>>(raw, Json.Options)!;

        Assert.Equal(10, timeline.Count); // every status change is shown...
        Assert.Equal(ApplicationStatus.Approved, timeline[0].ToStatus);
        Assert.Contains(timeline, e => e.Action == LoanAction.RequestInfo && e.Message == InfoRequest);
        Assert.Contains(timeline, e => e.Action == LoanAction.Resubmit && e.Message == ResubmitComment);

        // ...but nothing internal appears anywhere in the response (UAT-40 step 2).
        foreach (var hidden in new[] { RecommendComment, ReturnComment, SecondRecommendComment, ApproveReason })
        {
            Assert.DoesNotContain(hidden, raw);
        }
        Assert.DoesNotContain(j.OfficerUser.Email, raw);
        Assert.DoesNotContain(j.OfficerUser.Id, raw);
        Assert.DoesNotContain("\"recommendation\"", raw, StringComparison.OrdinalIgnoreCase);
        Assert.All(timeline, e => Assert.Equal(
            e.Action is LoanAction.Create or LoanAction.Submit or LoanAction.Resubmit ? ApplicantView.ApplicantActor : ApplicantView.BankActor,
            e.Actor));
    }

    [Fact]
    public async Task Rejected_applicant_sees_the_standard_message_and_not_the_reason()
    {
        // UAT-40 step 3 / US-05 #5
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        var id = await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft(1_000_000m));
        await DocumentApi.UploadPdfAsync(applicant, id);
        await Ok(applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { }));
        await Ok(officer.PostAsync($"/api/applications/{id}/start-review", null));
        await Ok(officer.PostAsJsonAsync($"/api/applications/{id}/recommend", new { recommendation = "Reject", comment = "Amount too high relative to revenue." }));
        await Ok(approver.PostAsJsonAsync($"/api/applications/{id}/reject", new { reason = RejectReason }));

        var application = await applicant.GetFromJsonAsync<LoanApplicationResponse>($"/api/my/applications/{id}", Json.Options);
        var raw = await applicant.GetStringAsync($"/api/my/applications/{id}/timeline");

        Assert.Equal(ApplicantView.RejectionMessage, application!.MessageFromBank);
        Assert.Contains(ApplicantView.RejectionMessage, raw);
        Assert.DoesNotContain(RejectReason, raw);
        Assert.DoesNotContain("Amount too high", raw);
    }

    [Fact]
    public async Task Info_request_is_shown_prominently_until_the_applicant_resubmits()
    {
        // UAT-25 step 2 / US-06
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var id = await ApplicationScenarios.CreateDraftAsync(applicant, ApplicationScenarios.EligibleDraft());
        await DocumentApi.UploadPdfAsync(applicant, id);
        await Ok(applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { }));
        await Ok(officer.PostAsync($"/api/applications/{id}/start-review", null));
        await Ok(officer.PostAsJsonAsync($"/api/applications/{id}/request-info", new { comment = InfoRequest }));

        var waiting = await applicant.GetFromJsonAsync<LoanApplicationResponse>($"/api/my/applications/{id}", Json.Options);
        await Ok(applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { }));
        var resubmitted = await applicant.GetFromJsonAsync<LoanApplicationResponse>($"/api/my/applications/{id}", Json.Options);

        Assert.Equal(InfoRequest, waiting!.MessageFromBank);
        Assert.Null(resubmitted!.MessageFromBank);
    }

    [Fact]
    public async Task Another_applicants_timeline_is_not_found()
    {
        var j = await AppAJourneyAsync();
        var otherApplicant = await factory.CreateClientAsAsync(UserRole.Applicant);

        var response = await otherApplicant.GetAsync($"/api/my/applications/{j.Id}/timeline");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
