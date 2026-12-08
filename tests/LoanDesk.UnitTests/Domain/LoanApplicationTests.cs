using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using static LoanDesk.UnitTests.Domain.TestData;

namespace LoanDesk.UnitTests.Domain;

public class LoanApplicationTests
{
    // ----- Draft and editing (US-02, A-08) -----

    [Fact]
    public void New_draft_has_draft_status_and_a_created_audit_entry()
    {
        var application = LoanApplication.CreateDraft(Applicant, LoanApplicationDetails.Empty, Now);

        Assert.Equal(ApplicationStatus.Draft, application.Status);
        Assert.Equal(Applicant.UserId, application.ApplicantId);
        var entry = Assert.Single(application.AuditEntries);
        Assert.Equal(LoanAction.Create, entry.Action);
        Assert.Null(entry.FromStatus);
        Assert.Equal(ApplicationStatus.Draft, entry.ToStatus);
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.InfoRequested)]
    public void Details_can_be_updated_while_editable(ApplicationStatus status)
    {
        var application = InStatus(status);
        var updated = CompleteDetails() with { RequestedAmount = 180_000m };

        application.UpdateDetails(updated, Now.AddHours(1));

        Assert.Equal(180_000m, application.Details.RequestedAmount);
        Assert.Equal(Now.AddHours(1), application.LastUpdatedAtUtc);
    }

    [Theory]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.UnderReview)]
    [InlineData(ApplicationStatus.PendingApproval)]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void Details_and_documents_are_locked_outside_editable_statuses(ApplicationStatus status)
    {
        var application = InStatus(status);
        var documentId = application.Documents.First().Id;

        Assert.Throws<DomainConflictException>(() => application.UpdateDetails(CompleteDetails(), Now));
        Assert.Throws<DomainConflictException>(() => application.AddDocument("x.pdf", "s.pdf", 10, Now));
        Assert.Throws<DomainConflictException>(() => application.RemoveDocument(documentId, Now));
    }

    // ----- Documents (US-03, A-05) -----

    [Fact]
    public void Fifth_document_is_accepted_and_sixth_is_refused()
    {
        var application = DraftReadyToSubmit(); // already has 1 document
        for (var i = 2; i <= LoanApplication.MaxDocuments; i++)
        {
            application.AddDocument($"doc{i}.pdf", $"stored-{i}.pdf", 100, Now);
        }

        Assert.Equal(5, application.Documents.Count);
        var error = Assert.Throws<DomainValidationException>(
            () => application.AddDocument("doc6.pdf", "stored-6.pdf", 100, Now));
        Assert.Contains("Maximum 5 documents", error.Message);
        Assert.Equal(5, application.Documents.Count);
    }

    [Fact]
    public void Document_can_be_removed_from_a_draft()
    {
        var application = DraftReadyToSubmit();

        application.RemoveDocument(application.Documents.Single().Id, Now);

        Assert.Empty(application.Documents);
    }

    // ----- Submission (US-04, T1) -----

    [Fact]
    public void Complete_draft_with_a_document_can_be_submitted()
    {
        var application = DraftReadyToSubmit();

        application.Submit(Applicant, Eligible, Now);

        Assert.Equal(ApplicationStatus.Submitted, application.Status);
        var entry = application.AuditEntries.Last();
        Assert.Equal((ApplicationStatus?)ApplicationStatus.Draft, entry.FromStatus);
        Assert.Equal(ApplicationStatus.Submitted, entry.ToStatus);
    }

    [Fact]
    public void Submit_without_documents_is_refused()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails(), Now);

        var error = Assert.Throws<DomainValidationException>(() => application.Submit(Applicant, Eligible, Now));

        Assert.Equal(["At least one supporting document is required."], error.Errors);
        Assert.Equal(ApplicationStatus.Draft, application.Status);
    }

    [Fact]
    public void Submit_of_empty_draft_lists_every_missing_field_and_the_document()
    {
        var application = LoanApplication.CreateDraft(Applicant, LoanApplicationDetails.Empty, Now);

        var error = Assert.Throws<DomainValidationException>(() => application.Submit(Applicant, Eligible, Now));

        Assert.Equal(9, error.Errors.Count); // 8 required fields + 1 document
        Assert.Contains("RequestedAmount is required.", error.Errors);
        Assert.Single(application.AuditEntries); // still only "Create"
    }

    [Fact]
    public void Eligibility_failures_are_reported_together_with_missing_documents()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails(), Now);
        var ineligible = new StubEligibility(["Amount rule failed.", "Tenure rule failed."]);

        var error = Assert.Throws<DomainValidationException>(() => application.Submit(Applicant, ineligible, Now));

        Assert.Equal(
            ["Amount rule failed.", "Tenure rule failed.", "At least one supporting document is required."],
            error.Errors);
        Assert.Equal(ApplicationStatus.Draft, application.Status);
    }

    [Fact]
    public void Resubmit_also_applies_the_eligibility_rules()
    {
        var application = InStatus(ApplicationStatus.InfoRequested);

        Assert.Throws<DomainValidationException>(
            () => application.Resubmit(Applicant, new StubEligibility(["Tenure rule failed."]), null, Now));
        Assert.Equal(ApplicationStatus.InfoRequested, application.Status);
    }

    [Fact]
    public void Whitespace_only_text_counts_as_missing()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails() with { Purpose = "   " }, Now);
        application.AddDocument("a.pdf", "s.pdf", 10, Now);

        var error = Assert.Throws<DomainValidationException>(() => application.Submit(Applicant, Eligible, Now));

        Assert.Equal(["Purpose is required."], error.Errors);
    }

    // ----- Comments (FR-22, FR-23, FR-31, FR-33) -----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Request_info_without_comment_is_refused_and_changes_nothing(string? comment)
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        var entriesBefore = application.AuditEntries.Count;

        Assert.Throws<DomainValidationException>(() => application.RequestInformation(Officer, comment, Now));

        Assert.Equal(ApplicationStatus.UnderReview, application.Status);
        Assert.Equal(entriesBefore, application.AuditEntries.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Every_comment_required_action_refuses_an_empty_comment(string? comment)
    {
        Assert.Throws<DomainValidationException>(() =>
            InStatus(ApplicationStatus.UnderReview).Recommend(Officer, Recommendation.Approve, comment, Now));
        Assert.Throws<DomainValidationException>(() =>
            InStatus(ApplicationStatus.PendingApproval).Approve(Approver, comment, Now));
        Assert.Throws<DomainValidationException>(() =>
            InStatus(ApplicationStatus.PendingApproval).Reject(Approver, comment, Now));
        Assert.Throws<DomainValidationException>(() =>
            InStatus(ApplicationStatus.PendingApproval).ReturnForReview(Approver, comment, Now));
    }

    [Fact]
    public void Comment_is_stored_trimmed()
    {
        var application = InStatus(ApplicationStatus.UnderReview);

        application.RequestInformation(Officer, "  Please upload accounts.  ", Now);

        Assert.Equal("Please upload accounts.", application.AuditEntries.Last().Comment);
    }

    // ----- Info requested loop (US-06, T3/T4) -----

    [Fact]
    public void Resubmit_after_info_request_returns_to_submitted()
    {
        var application = InStatus(ApplicationStatus.InfoRequested);

        application.Resubmit(Applicant, Eligible, comment: null, Now);

        Assert.Equal(ApplicationStatus.Submitted, application.Status);
    }

    [Fact]
    public void Resubmit_is_refused_if_all_documents_were_removed()
    {
        var application = InStatus(ApplicationStatus.InfoRequested);
        application.RemoveDocument(application.Documents.Single().Id, Now);

        Assert.Throws<DomainValidationException>(() => application.Resubmit(Applicant, Eligible, null, Now));
        Assert.Equal(ApplicationStatus.InfoRequested, application.Status);
    }

    // ----- Recommendation and decision (US-09, US-10, A-04) -----

    [Fact]
    public void Recommend_records_recommendation_and_recommender()
    {
        var application = InStatus(ApplicationStatus.UnderReview);

        application.Recommend(Officer, Recommendation.Reject, "Weak cash flow.", Now);

        Assert.Equal(ApplicationStatus.PendingApproval, application.Status);
        Assert.Equal(Recommendation.Reject, application.Recommendation);
        Assert.Equal(Officer.UserId, application.RecommendedByUserId);
        Assert.Equal(Recommendation.Reject, application.AuditEntries.Last().Recommendation);
    }

    [Fact]
    public void Different_approver_can_approve()
    {
        var application = InStatus(ApplicationStatus.PendingApproval);

        application.Approve(Approver, "Meets credit policy.", Now);

        Assert.Equal(ApplicationStatus.Approved, application.Status);
        Assert.Equal(Approver.UserId, application.AuditEntries.Last().UserId);
    }

    [Fact]
    public void Recommender_cannot_make_the_final_decision()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        application.Recommend(OfficerApprover, Recommendation.Approve, "Quotation verified.", Now);
        var entriesBefore = application.AuditEntries.Count;

        var approve = Assert.Throws<DomainConflictException>(() => application.Approve(OfficerApprover, "Test", Now));
        Assert.Throws<DomainConflictException>(() => application.Reject(OfficerApprover, "Test", Now));

        Assert.Contains("cannot make the final decision", approve.Message);
        Assert.Equal(ApplicationStatus.PendingApproval, application.Status);
        Assert.Equal(entriesBefore, application.AuditEntries.Count); // failed attempts are not audited
    }

    [Fact]
    public void Recommender_cannot_return_their_own_recommendation()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        application.Recommend(OfficerApprover, Recommendation.Approve, "Quotation verified.", Now);
        var entriesBefore = application.AuditEntries.Count;

        var error = Assert.Throws<DomainConflictException>(
            () => application.ReturnForReview(OfficerApprover, "Second thoughts.", Now));

        Assert.Equal("The user who recommended an application cannot return it for review.", error.Message);
        Assert.Equal(ApplicationStatus.PendingApproval, application.Status);
        Assert.Equal(OfficerApprover.UserId, application.RecommendedByUserId); // recommendation kept
        Assert.Equal(entriesBefore, application.AuditEntries.Count);
    }

    [Fact]
    public void Four_eyes_check_uses_the_latest_recommender_after_a_return()
    {
        // officer1 recommends, approver returns it, officerapprover recommends again.
        var application = InStatus(ApplicationStatus.PendingApproval);
        application.ReturnForReview(Approver, "Please verify collateral valuation.", Now);
        Assert.Null(application.RecommendedByUserId);
        application.Recommend(OfficerApprover, Recommendation.Approve, "Collateral verified.", Now);

        // The latest recommender is blocked...
        Assert.Throws<DomainConflictException>(() => application.Approve(OfficerApprover, "Test", Now));

        // ...but the earlier recommender is not the latest one, so the rule does not block them.
        application.Approve(Officer, "Approved after verification.", Now);
        Assert.Equal(ApplicationStatus.Approved, application.Status);
    }

    [Theory]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void No_action_is_possible_after_a_final_decision(ApplicationStatus finalStatus)
    {
        var application = InStatus(finalStatus);

        Assert.Throws<DomainConflictException>(() => application.Submit(Applicant, Eligible, Now));
        Assert.Throws<DomainConflictException>(() => application.StartReview(Officer, Now));
        Assert.Throws<DomainConflictException>(() => application.Approve(Approver, "Again", Now));
        Assert.Throws<DomainConflictException>(() => application.Reject(Approver, "Again", Now));
        Assert.Throws<DomainConflictException>(() => application.ReturnForReview(Approver, "Again", Now));
        Assert.Equal(finalStatus, application.Status);
    }

    [Fact]
    public void Approving_a_draft_is_refused_before_the_comment_is_checked()
    {
        var application = DraftReadyToSubmit();

        // Status is checked first, so this is a conflict (409), not a validation error (400).
        Assert.Throws<DomainConflictException>(() => application.Approve(Approver, reason: null, Now));
    }

    // ----- Queue order and concurrency -----

    [Fact]
    public void Submitted_time_is_set_on_first_submission_and_kept_on_resubmission()
    {
        var application = DraftReadyToSubmit();
        Assert.Null(application.SubmittedAtUtc);

        application.Submit(Applicant, Eligible, Now.AddDays(1));
        application.StartReview(Officer, Now.AddDays(2));
        application.RequestInformation(Officer, "Please upload accounts.", Now.AddDays(2));
        application.Resubmit(Applicant, Eligible, null, Now.AddDays(5));

        Assert.Equal(Now.AddDays(1), application.SubmittedAtUtc); // keeps its place in the queue
    }

    [Fact]
    public void Version_increases_on_every_change_but_not_on_a_refused_action()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails(), Now);
        var versions = new List<int> { application.Version };

        application.UpdateDetails(CompleteDetails(), Now);                       versions.Add(application.Version);
        application.AddDocument("a.pdf", "s.pdf", 10, Now);                      versions.Add(application.Version);
        application.Submit(Applicant, Eligible, Now);                            versions.Add(application.Version);
        Assert.Throws<DomainConflictException>(() => application.Approve(Approver, "x", Now));
        versions.Add(application.Version);

        Assert.Equal([0, 1, 2, 3, 3], versions);
    }

    // ----- Audit trail (US-12) -----

    [Fact]
    public void Full_journey_with_info_request_produces_eight_audit_entries_in_order()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails(), Now);
        application.AddDocument("statement.pdf", "s1.pdf", 100, Now);
        application.Submit(Applicant, Eligible, Now.AddDays(1));
        application.StartReview(Officer, Now.AddDays(2));
        application.RequestInformation(Officer, "Please upload 2025 audited accounts.", Now.AddDays(2));
        application.Resubmit(Applicant, Eligible, null, Now.AddDays(5));
        application.StartReview(Officer, Now.AddDays(5));
        application.Recommend(Officer, Recommendation.Approve, "Healthy cash flow.", Now.AddDays(6));
        application.Approve(Approver, "Meets credit policy.", Now.AddDays(6));

        Assert.Equal(
            [
                LoanAction.Create, LoanAction.Submit, LoanAction.StartReview, LoanAction.RequestInfo,
                LoanAction.Resubmit, LoanAction.StartReview, LoanAction.Recommend, LoanAction.Approve,
            ],
            application.AuditEntries.Select(e => e.Action));

        var approval = application.AuditEntries.Last();
        Assert.Equal((ApplicationStatus?)ApplicationStatus.PendingApproval, approval.FromStatus);
        Assert.Equal(ApplicationStatus.Approved, approval.ToStatus);
        Assert.Equal(UserRole.Approver, approval.UserRole);
        Assert.Equal("Meets credit policy.", approval.Comment);
        Assert.Equal(Now.AddDays(6), approval.OccurredAtUtc);
    }
}
