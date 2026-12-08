using LoanDesk.Api.Auth;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.Api.Applications;

/// <summary>
/// The applicant's own applications. Staff endpoints will live under /api/applications.
/// Errors are thrown as exceptions and turned into ProblemDetails by ApiExceptionHandler.
/// </summary>
[ApiController]
[Route("api/my/applications")]
[Authorize(Policy = Policies.Applicant)]
public sealed class MyApplicationsController(ApplicantApplicationService service) : ControllerBase
{
    private Actor CurrentApplicant => new(User.GetUserId(), UserRole.Applicant);

    [HttpGet]
    public Task<IReadOnlyList<LoanApplicationSummary>> List(CancellationToken ct) =>
        service.ListAsync(CurrentApplicant, ct);

    [HttpGet("{id:guid}", Name = nameof(GetMyApplication))]
    [ProducesResponseType<LoanApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<LoanApplicationResponse> GetMyApplication(Guid id, CancellationToken ct) =>
        service.GetAsync(CurrentApplicant, id, ct);

    /// <summary>US-05: the applicant's timeline, filtered as described in A-16, newest first.</summary>
    [HttpGet("{id:guid}/timeline")]
    [ProducesResponseType<IReadOnlyList<ApplicantTimelineEntry>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<ApplicantTimelineEntry>> GetTimeline(Guid id, CancellationToken ct) =>
        service.GetTimelineAsync(CurrentApplicant, id, ct);

    /// <summary>US-02: create a draft. All fields optional.</summary>
    [HttpPost]
    [ProducesResponseType<LoanApplicationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(SaveDraftRequest request, CancellationToken ct)
    {
        var created = await service.CreateDraftAsync(CurrentApplicant, request, ct);
        return CreatedAtRoute(nameof(GetMyApplication), new { id = created.Id }, created);
    }

    /// <summary>US-02: save changes. Only in Draft or Info Requested, otherwise 409.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<LoanApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<LoanApplicationResponse> Update(Guid id, SaveDraftRequest request, CancellationToken ct) =>
        service.UpdateDraftAsync(CurrentApplicant, id, request, ct);

    /// <summary>US-04 / US-06: submit or resubmit. Failed rules come back together as 400.</summary>
    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<LoanApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<LoanApplicationResponse> Submit(Guid id, SubmitRequest? request, CancellationToken ct) =>
        service.SubmitAsync(CurrentApplicant, id, request?.Comment, ct);

    // ----- Documents (US-03) -----

    /// <summary>Upload one PDF as multipart/form-data, field name "file".</summary>
    [HttpPost("{id:guid}/documents")]
    [RequestSizeLimit(DocumentRules.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentRules.MaxRequestBytes)]
    [ProducesResponseType<DocumentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UploadDocument(Guid id, IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        var document = await service.UploadDocumentAsync(CurrentApplicant, id, file.FileName, file.Length, content, ct);
        return CreatedAtAction(nameof(DownloadDocument), new { id, documentId = document.Id }, document);
    }

    /// <summary>Download as an attachment (never displayed inline in the browser).</summary>
    [HttpGet("{id:guid}/documents/{documentId:guid}")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadDocument(Guid id, Guid documentId, CancellationToken ct)
    {
        var download = await service.DownloadDocumentAsync(CurrentApplicant, id, documentId, ct);
        return File(download.Content, "application/pdf", download.FileName); // File() disposes the stream
    }

    [HttpDelete("{id:guid}/documents/{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteDocument(Guid id, Guid documentId, CancellationToken ct)
    {
        await service.DeleteDocumentAsync(CurrentApplicant, id, documentId, ct);
        return NoContent();
    }
}
