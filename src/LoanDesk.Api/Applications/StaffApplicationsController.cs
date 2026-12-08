using LoanDesk.Api.Auth;
using LoanDesk.Application.Review;
using LoanDesk.Application.Timeline;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.Api.Applications;

/// <summary>
/// Staff view of applications. Reading needs the Staff policy (Officer or Approver);
/// each action needs the role that performs it. What a user may *see* is decided by
/// StaffApplicationService.CanView, so unseen applications return 404.
/// </summary>
[ApiController]
[Route("api/applications")]
[Authorize(Policy = Policies.Staff)]
public sealed class StaffApplicationsController(StaffApplicationService service) : ControllerBase
{
    private StaffUser CurrentStaff => new(
        User.GetUserId(),
        IsLoanOfficer: User.IsInRole(Policies.LoanOfficer),
        IsApprover: User.IsInRole(Policies.Approver));

    /// <summary>US-07: review queue, oldest submission first, 20 per page.</summary>
    [HttpGet("review-queue")]
    [Authorize(Policy = Policies.LoanOfficer)]
    public Task<PagedResult<ReviewQueueItem>> ReviewQueue([FromQuery] ReviewQueueFilter filter, CancellationToken ct) =>
        service.GetReviewQueueAsync(filter, ct);

    /// <summary>US-10 #1: approval queue, Pending Approval only, oldest submission first.</summary>
    [HttpGet("approval-queue")]
    [Authorize(Policy = Policies.Approver)]
    public Task<PagedResult<ReviewQueueItem>> ApprovalQueue([FromQuery] ApprovalQueueFilter filter, CancellationToken ct) =>
        service.GetApprovalQueueAsync(filter, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StaffApplicationResponse> Get(Guid id, CancellationToken ct) =>
        service.GetAsync(CurrentStaff, id, ct);

    /// <summary>US-12: full audit trail, newest first. There is deliberately no endpoint to change it (FR-61).</summary>
    [HttpGet("{id:guid}/timeline")]
    [ProducesResponseType<IReadOnlyList<StaffTimelineEntry>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<StaffTimelineEntry>> GetTimeline(Guid id, CancellationToken ct) =>
        service.GetTimelineAsync(CurrentStaff, id, ct);

    /// <summary>FR-24: staff download of a supporting document.</summary>
    [HttpGet("{id:guid}/documents/{documentId:guid}")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadDocument(Guid id, Guid documentId, CancellationToken ct)
    {
        var download = await service.DownloadDocumentAsync(CurrentStaff, id, documentId, ct);
        return File(download.Content, "application/pdf", download.FileName);
    }

    // ----- Loan Officer actions (T2, T3, T5) -----

    [HttpPost("{id:guid}/start-review")]
    [Authorize(Policy = Policies.LoanOfficer)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> StartReview(Guid id, CancellationToken ct) =>
        service.StartReviewAsync(CurrentStaff, id, ct);

    [HttpPost("{id:guid}/request-info")]
    [Authorize(Policy = Policies.LoanOfficer)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> RequestInfo(Guid id, RequestInfoRequest request, CancellationToken ct) =>
        service.RequestInformationAsync(CurrentStaff, id, request.Comment, ct);

    [HttpPost("{id:guid}/recommend")]
    [Authorize(Policy = Policies.LoanOfficer)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> Recommend(Guid id, RecommendRequest request, CancellationToken ct) =>
        service.RecommendAsync(CurrentStaff, id, request.Recommendation!.Value, request.Comment, ct);

    // ----- Approver actions (T6, T7, T8) -----

    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.Approver)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> Approve(Guid id, DecisionRequest request, CancellationToken ct) =>
        service.ApproveAsync(CurrentStaff, id, request.Reason, ct);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.Approver)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> Reject(Guid id, DecisionRequest request, CancellationToken ct) =>
        service.RejectAsync(CurrentStaff, id, request.Reason, ct);

    [HttpPost("{id:guid}/return-for-review")]
    [Authorize(Policy = Policies.Approver)]
    [ProducesResponseType<StaffApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StaffApplicationResponse> ReturnForReview(Guid id, ReturnForReviewRequest request, CancellationToken ct) =>
        service.ReturnForReviewAsync(CurrentStaff, id, request.Comment, ct);
}
