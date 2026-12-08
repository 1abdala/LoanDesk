using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Review;

/// <summary>Use cases of Loan Officers (US-07 - US-09) and Approvers (US-10, US-11).</summary>
public sealed class StaffApplicationService(
    ILoanApplicationRepository repository,
    IReviewQueueQueries queries,
    IDocumentStorage storage,
    IUserDirectory users,
    TimeProvider timeProvider)
{
    private static readonly LoanAction[] OfficerActions = [LoanAction.StartReview, LoanAction.RequestInfo, LoanAction.Recommend];
    private static readonly LoanAction[] ApproverActions = [LoanAction.Approve, LoanAction.Reject, LoanAction.ReturnForReview];

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public Task<PagedResult<ReviewQueueItem>> GetReviewQueueAsync(ReviewQueueFilter filter, CancellationToken ct) =>
        queries.GetReviewQueueAsync(filter, ct);

    /// <summary>US-10 #1: approvers only ever see applications waiting for a decision.</summary>
    public Task<PagedResult<ReviewQueueItem>> GetApprovalQueueAsync(ApprovalQueueFilter filter, CancellationToken ct) =>
        queries.GetReviewQueueAsync(
            new ReviewQueueFilter { Status = ApplicationStatus.PendingApproval, Page = filter.Page, PageSize = filter.PageSize },
            ct);

    public async Task<StaffApplicationResponse> GetAsync(StaffUser staff, Guid id, CancellationToken ct) =>
        ToResponse(await LoadVisibleAsync(staff, id, ct), staff);

    /// <summary>US-12: the full audit trail, newest first, with who did each step.</summary>
    public async Task<IReadOnlyList<StaffTimelineEntry>> GetTimelineAsync(StaffUser staff, Guid id, CancellationToken ct)
    {
        var application = await LoadVisibleAsync(staff, id, ct);
        var entries = application.AuditEntries.OrderByDescending(e => e.OccurredAtUtc).ToList();
        var emails = await users.GetEmailsAsync(entries.Select(e => e.UserId).Distinct().ToList(), ct);

        return entries
            .Select(e => new StaffTimelineEntry(
                e.Id, e.Action, e.FromStatus, e.ToStatus,
                e.UserId, emails.GetValueOrDefault(e.UserId), e.UserRole,
                e.Recommendation, e.Comment, e.OccurredAtUtc))
            .ToList();
    }

    public async Task<DocumentDownload> DownloadDocumentAsync(StaffUser staff, Guid id, Guid documentId, CancellationToken ct)
    {
        var application = await LoadVisibleAsync(staff, id, ct);
        var document = application.Documents.SingleOrDefault(d => d.Id == documentId)
            ?? throw new NotFoundException("Document not found.");
        return new DocumentDownload(await storage.OpenReadAsync(document.StoredFileName, ct), document.OriginalFileName);
    }

    // ----- Loan Officer actions ----------------------------------------------

    public Task<StaffApplicationResponse> StartReviewAsync(StaffUser officer, Guid id, CancellationToken ct) =>
        ActAsOfficerAsync(officer, id, (application, actor) => application.StartReview(actor, UtcNow), ct);

    public Task<StaffApplicationResponse> RequestInformationAsync(StaffUser officer, Guid id, string comment, CancellationToken ct) =>
        ActAsOfficerAsync(officer, id, (application, actor) => application.RequestInformation(actor, comment, UtcNow), ct);

    public Task<StaffApplicationResponse> RecommendAsync(
        StaffUser officer, Guid id, Recommendation recommendation, string comment, CancellationToken ct) =>
        ActAsOfficerAsync(officer, id, (application, actor) => application.Recommend(actor, recommendation, comment, UtcNow), ct);

    private Task<StaffApplicationResponse> ActAsOfficerAsync(
        StaffUser officer, Guid id, Action<LoanApplication, Actor> action, CancellationToken ct) =>
        ActAsync(officer, UserRole.LoanOfficer, id, action, ct);

    // ----- Approver actions -----------------------------------------------------

    public Task<StaffApplicationResponse> ApproveAsync(StaffUser approver, Guid id, string reason, CancellationToken ct) =>
        ActAsync(approver, UserRole.Approver, id, (application, actor) => application.Approve(actor, reason, UtcNow), ct);

    public Task<StaffApplicationResponse> RejectAsync(StaffUser approver, Guid id, string reason, CancellationToken ct) =>
        ActAsync(approver, UserRole.Approver, id, (application, actor) => application.Reject(actor, reason, UtcNow), ct);

    public Task<StaffApplicationResponse> ReturnForReviewAsync(StaffUser approver, Guid id, string comment, CancellationToken ct) =>
        ActAsync(approver, UserRole.Approver, id, (application, actor) => application.ReturnForReview(actor, comment, UtcNow), ct);

    /// <summary>
    /// Load, let the domain apply the action, save. The role recorded in the audit trail is
    /// the role the action belongs to, so a user with both roles is logged correctly.
    /// </summary>
    private async Task<StaffApplicationResponse> ActAsync(
        StaffUser staff, UserRole role, Guid id, Action<LoanApplication, Actor> action, CancellationToken ct)
    {
        var application = await LoadVisibleAsync(staff, id, ct);
        action(application, new Actor(staff.UserId, role)); // domain checks status (409), comment (400), four-eyes (409)
        await repository.SaveChangesAsync(ct);              // concurrency check (409)
        return ToResponse(application, staff);
    }

    // ----- Visibility ----------------------------------------------------------

    /// <summary>
    /// FR-30. Officers see every submitted application. Approvers see those waiting for a
    /// decision, plus, read-only, those they approved or rejected themselves. Nobody on the
    /// staff side sees drafts. Anything else is "not found".
    /// </summary>
    public static bool CanView(StaffUser staff, LoanApplication application) =>
        application.Status != ApplicationStatus.Draft
        && (staff.IsLoanOfficer
            || (staff.IsApprover && (application.Status == ApplicationStatus.PendingApproval || DecidedBy(staff, application))));

    // A decided application is in a final status, so at most one Approve or Reject entry exists.
    private static bool DecidedBy(StaffUser staff, LoanApplication application) =>
        application.AuditEntries.Any(e => e.Action is LoanAction.Approve or LoanAction.Reject && e.UserId == staff.UserId);

    private async Task<LoanApplication> LoadVisibleAsync(StaffUser staff, Guid id, CancellationToken ct)
    {
        var application = await repository.GetAsync(id, ct);
        if (application is null || !CanView(staff, application))
        {
            throw new NotFoundException("Application not found.");
        }
        return application;
    }

    private static StaffApplicationResponse ToResponse(LoanApplication a, StaffUser staff)
    {
        // Buttons the UI should show: allowed by the state machine AND by this user's roles.
        // The recommender gets no approver actions on their own recommendation (A-04, four-eyes).
        var canActAsApprover = staff.IsApprover && a.RecommendedByUserId != staff.UserId;
        var available = LoanApplicationStateMachine.AllowedActions(a.Status)
            .Where(action => (staff.IsLoanOfficer && OfficerActions.Contains(action))
                          || (canActAsApprover && ApproverActions.Contains(action)))
            .ToList();

        return new StaffApplicationResponse(
            a.Id, a.Status, a.ApplicantId,
            a.Details.CompanyName, a.Details.SsmRegistrationNumber, a.Details.DateOfIncorporation, a.Details.Industry,
            a.Details.AnnualRevenue, a.Details.RequestedAmount, a.Details.Purpose, a.Details.TenureMonths,
            a.Documents.OrderBy(d => d.UploadedAtUtc)
                .Select(d => new DocumentResponse(d.Id, d.OriginalFileName, d.SizeBytes, d.UploadedAtUtc)).ToList(),
            a.Recommendation, a.RecommendedByUserId, available,
            a.SubmittedAtUtc, a.LastUpdatedAtUtc, a.Version);
    }
}
