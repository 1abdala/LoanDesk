using LoanDesk.Application.Common;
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
