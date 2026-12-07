using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Review;

/// <summary>Use cases of Loan Officers (US-07 - US-09); Approver actions are added in the next step.</summary>
public sealed class StaffApplicationService(
    ILoanApplicationRepository repository,
    IReviewQueueQueries queries,
    IDocumentStorage storage,
    TimeProvider timeProvider)
{
    private static readonly LoanAction[] OfficerActions = [LoanAction.StartReview, LoanAction.RequestInfo, LoanAction.Recommend];
    private static readonly LoanAction[] ApproverActions = [LoanAction.Approve, LoanAction.Reject, LoanAction.ReturnForReview];

    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public Task<PagedResult<ReviewQueueItem>> GetReviewQueueAsync(ReviewQueueFilter filter, CancellationToken ct) =>
        queries.GetReviewQueueAsync(filter, ct);

    public async Task<StaffApplicationResponse> GetAsync(StaffUser staff, Guid id, CancellationToken ct) =>
        ToResponse(await LoadVisibleAsync(staff, id, ct), staff);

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

    private async Task<StaffApplicationResponse> ActAsOfficerAsync(
        StaffUser officer, Guid id, Action<LoanApplication, Actor> action, CancellationToken ct)
    {
        var application = await LoadVisibleAsync(officer, id, ct);
        action(application, new Actor(officer.UserId, UserRole.LoanOfficer)); // domain checks status (409) and comment (400)
        await repository.SaveChangesAsync(ct);                                   // concurrency check (409)
        return ToResponse(application, officer);
    }

    // ----- Visibility ----------------------------------------------------------

    /// <summary>
    /// Officers see every submitted application; Approvers only those waiting for a
    /// decision; nobody on the staff side sees drafts. Anything else is "not found".
    /// </summary>
    public static bool CanView(StaffUser staff, ApplicationStatus status) =>
        status != ApplicationStatus.Draft
        && (staff.IsLoanOfficer || (staff.IsApprover && status == ApplicationStatus.PendingApproval));

    private async Task<LoanApplication> LoadVisibleAsync(StaffUser staff, Guid id, CancellationToken ct)
    {
        var application = await repository.GetAsync(id, ct);
        if (application is null || !CanView(staff, application.Status))
        {
            throw new NotFoundException("Application not found.");
        }
        return application;
    }

    private static StaffApplicationResponse ToResponse(LoanApplication a, StaffUser staff)
    {
        // Buttons the UI should show: allowed by the state machine AND by this user's roles.
        var available = LoanApplicationStateMachine.AllowedActions(a.Status)
            .Where(action => (staff.IsLoanOfficer && OfficerActions.Contains(action))
                          || (staff.IsApprover && ApproverActions.Contains(action)))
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
