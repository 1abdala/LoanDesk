using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Timeline;

/// <summary>
/// A-16: what an applicant may see of the audit trail. Internal recommendation comments,
/// decision reasons and return-for-review comments are never shown, and a rejection is
/// explained with a fixed standard message (a customer-facing message is FE-05).
/// </summary>
public static class ApplicantView
{
    public const string RejectionMessage = "Your application was not approved. Please contact the bank for details.";
    public const string ApplicantActor = "You";
    public const string BankActor = "Bank";

    /// <summary>Newest first (FR-62).</summary>
    public static IReadOnlyList<ApplicantTimelineEntry> Timeline(LoanApplication application) =>
        application.AuditEntries
            .OrderByDescending(e => e.OccurredAtUtc)
            .Select(e => new ApplicantTimelineEntry(
                e.Action, e.FromStatus, e.ToStatus,
                IsApplicantAction(e.Action) ? ApplicantActor : BankActor,
                MessageFor(e),
                e.OccurredAtUtc))
            .ToList();

    /// <summary>
    /// The message to show prominently on the application page: the officer's question
    /// while information is requested (US-06), the standard message after a rejection (US-05 #5).
    /// </summary>
    public static string? MessageFromBank(LoanApplication application) => application.Status switch
    {
        ApplicationStatus.InfoRequested => application.AuditEntries
            .Where(e => e.Action == LoanAction.RequestInfo)
            .MaxBy(e => e.OccurredAtUtc)?.Comment,
        ApplicationStatus.Rejected => RejectionMessage,
        _ => null,
    };

    // Allow-list, not block-list: a new action stays hidden until someone decides it may be shown.
    private static string? MessageFor(AuditEntry entry) => entry.Action switch
    {
        LoanAction.RequestInfo => entry.Comment,   // the question is addressed to the applicant
        LoanAction.Resubmit => entry.Comment,      // the applicant's own words
        LoanAction.Reject => RejectionMessage,     // never the internal reason
        _ => null,
    };

    private static bool IsApplicantAction(LoanAction action) =>
        action is LoanAction.Create or LoanAction.Submit or LoanAction.Resubmit;
}
