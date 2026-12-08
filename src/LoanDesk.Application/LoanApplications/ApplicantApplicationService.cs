using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.LoanApplications;

/// <summary>
/// Use cases of the Applicant (US-02, US-04, US-05, US-06). Each method:
/// load -> check ownership -> call the domain -> save. The business rules
/// themselves live in the domain; this class only coordinates.
/// </summary>
public sealed class ApplicantApplicationService(
    ILoanApplicationRepository repository,
    IEligibilityPolicy eligibility,
    IDocumentStorage storage,
    TimeProvider timeProvider)
{
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<LoanApplicationResponse> CreateDraftAsync(Actor applicant, SaveDraftRequest request, CancellationToken ct)
    {
        var application = LoanApplication.CreateDraft(applicant, request.ToDetails(), UtcNow);
        repository.Add(application);
        await repository.SaveChangesAsync(ct);
        return LoanApplicationResponse.From(application);
    }

    public Task<IReadOnlyList<LoanApplicationSummary>> ListAsync(Actor applicant, CancellationToken ct) =>
        repository.ListForApplicantAsync(applicant.UserId, ct);

    public async Task<LoanApplicationResponse> GetAsync(Actor applicant, Guid id, CancellationToken ct) =>
        LoanApplicationResponse.From(await LoadOwnedAsync(applicant, id, ct));

    /// <summary>US-05 #2, #4: the filtered timeline of A-16, newest first.</summary>
    public async Task<IReadOnlyList<ApplicantTimelineEntry>> GetTimelineAsync(Actor applicant, Guid id, CancellationToken ct) =>
        ApplicantView.Timeline(await LoadOwnedAsync(applicant, id, ct));

    public async Task<LoanApplicationResponse> UpdateDraftAsync(Actor applicant, Guid id, SaveDraftRequest request, CancellationToken ct)
    {
        var application = await LoadOwnedAsync(applicant, id, ct);
        application.UpdateDetails(request.ToDetails(), UtcNow);
        await repository.SaveChangesAsync(ct);
        return LoanApplicationResponse.From(application);
    }

    /// <summary>One "Submit" button for both first submission (T1) and resubmission (T4).</summary>
    public async Task<LoanApplicationResponse> SubmitAsync(Actor applicant, Guid id, string? comment, CancellationToken ct)
    {
        var application = await LoadOwnedAsync(applicant, id, ct);

        if (application.Status == ApplicationStatus.InfoRequested)
        {
            application.Resubmit(applicant, eligibility, comment, UtcNow);
        }
        else
        {
            // From Draft this is T1; from any other status the state machine refuses it (409).
            application.Submit(applicant, eligibility, UtcNow);
        }

        await repository.SaveChangesAsync(ct);
        return LoanApplicationResponse.From(application);
    }

    // ----- Documents (US-03) ---------------------------------------------------

    /// <summary>
    /// Order matters: validate everything first, then write the file, then save the
    /// database row - and delete the file again if the database save fails. The worst
    /// case is an unused file on disk, never a database row pointing at a missing file.
    /// </summary>
    public async Task<DocumentResponse> UploadDocumentAsync(
        Actor applicant, Guid id, string? fileName, long length, Stream content, CancellationToken ct)
    {
        var application = await LoadOwnedAsync(applicant, id, ct);
        var safeName = DocumentRules.SanitizeFileName(fileName);

        if (length == 0) throw new RequestValidationException("File", DocumentRules.Empty);
        if (length > DocumentRules.MaxFileSizeBytes) throw new RequestValidationException("File", DocumentRules.TooLarge);
        if (!safeName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new RequestValidationException("File", DocumentRules.NotPdf);
        }

        // At most 5 MB (checked above), so buffering in memory is bounded.
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length > DocumentRules.MaxFileSizeBytes) throw new RequestValidationException("File", DocumentRules.TooLarge);
        if (!DocumentRules.HasPdfSignature(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)))
        {
            throw new RequestValidationException("File", DocumentRules.NotPdf);
        }

        // Domain rules: editable status (409) and the 5-document limit (400). Nothing is written yet.
        var storedName = $"{Guid.NewGuid():N}.pdf";
        var document = application.AddDocument(safeName, storedName, buffer.Length, UtcNow);

        buffer.Position = 0;
        await storage.SaveAsync(storedName, buffer, ct);
        try
        {
            await repository.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(storedName, CancellationToken.None); // compensate
            throw;
        }

        return new DocumentResponse(document.Id, document.OriginalFileName, document.SizeBytes, document.UploadedAtUtc);
    }

    public async Task DeleteDocumentAsync(Actor applicant, Guid id, Guid documentId, CancellationToken ct)
    {
        var application = await LoadOwnedAsync(applicant, id, ct);
        var document = FindDocument(application, documentId);

        application.RemoveDocument(document.Id, UtcNow); // 409 if no longer editable
        await repository.SaveChangesAsync(ct);

        // After the database: if this fails, only an unused file is left behind.
        await storage.DeleteAsync(document.StoredFileName, ct);
    }

    public async Task<DocumentDownload> DownloadDocumentAsync(Actor applicant, Guid id, Guid documentId, CancellationToken ct)
    {
        var application = await LoadOwnedAsync(applicant, id, ct);
        var document = FindDocument(application, documentId);
        return new DocumentDownload(await storage.OpenReadAsync(document.StoredFileName, ct), document.OriginalFileName);
    }

    private static SupportingDocument FindDocument(LoanApplication application, Guid documentId) =>
        application.Documents.SingleOrDefault(d => d.Id == documentId)
        ?? throw new NotFoundException("Document not found.");

    /// <summary>
    /// Another applicant's application is reported as "not found", not "forbidden",
    /// so its existence is not revealed (A-15).
    /// </summary>
    private async Task<LoanApplication> LoadOwnedAsync(Actor applicant, Guid id, CancellationToken ct)
    {
        var application = await repository.GetAsync(id, ct);
        if (application is null || application.ApplicantId != applicant.UserId)
        {
            throw new NotFoundException("Application not found.");
        }
        return application;
    }
}
