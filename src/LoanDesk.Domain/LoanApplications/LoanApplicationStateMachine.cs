using LoanDesk.Domain.Common;

namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// The single source of truth for which status changes are allowed.
/// Mirrors the transition table in docs/process-flow.md (section 3.2).
/// Who may perform each action (the role) is enforced by API authorization.
/// </summary>
public static class LoanApplicationStateMachine
{
    public sealed record Transition(
        ApplicationStatus From,
        LoanAction Action,
        ApplicationStatus To,
        bool CommentRequired);

    public static IReadOnlyList<Transition> Transitions { get; } =
    [
        /* T1 */ new(ApplicationStatus.Draft,           LoanAction.Submit,          ApplicationStatus.Submitted,       CommentRequired: false),
        /* T2 */ new(ApplicationStatus.Submitted,       LoanAction.StartReview,     ApplicationStatus.UnderReview,     CommentRequired: false),
        /* T3 */ new(ApplicationStatus.UnderReview,     LoanAction.RequestInfo,     ApplicationStatus.InfoRequested,   CommentRequired: true),
        /* T4 */ new(ApplicationStatus.InfoRequested,   LoanAction.Resubmit,        ApplicationStatus.Submitted,       CommentRequired: false),
        /* T5 */ new(ApplicationStatus.UnderReview,     LoanAction.Recommend,       ApplicationStatus.PendingApproval, CommentRequired: true),
        /* T6 */ new(ApplicationStatus.PendingApproval, LoanAction.Approve,         ApplicationStatus.Approved,        CommentRequired: true),
        /* T7 */ new(ApplicationStatus.PendingApproval, LoanAction.Reject,          ApplicationStatus.Rejected,        CommentRequired: true),
        /* T8 */ new(ApplicationStatus.PendingApproval, LoanAction.ReturnForReview, ApplicationStatus.UnderReview,     CommentRequired: true),
    ];

    private static readonly Dictionary<(ApplicationStatus, LoanAction), Transition> Lookup =
        Transitions.ToDictionary(t => (t.From, t.Action));

    public static bool CanApply(ApplicationStatus from, LoanAction action) =>
        Lookup.ContainsKey((from, action));

    /// <summary>Returns the transition, or throws (HTTP 409) if it is not allowed.</summary>
    public static Transition GetTransition(ApplicationStatus from, LoanAction action) =>
        Lookup.TryGetValue((from, action), out var transition)
            ? transition
            : throw new DomainConflictException(
                $"Action '{action}' is not allowed when the application is in status '{from}'.");

    /// <summary>Actions available in a status; used by the UI to decide which buttons to show.</summary>
    public static IReadOnlyList<LoanAction> AllowedActions(ApplicationStatus from) =>
        Transitions.Where(t => t.From == from).Select(t => t.Action).ToList();

    /// <summary>The applicant may change details and documents only in these statuses (A-08).</summary>
    public static bool IsEditable(ApplicationStatus status) =>
        status is ApplicationStatus.Draft or ApplicationStatus.InfoRequested;

    public static bool IsFinal(ApplicationStatus status) =>
        status is ApplicationStatus.Approved or ApplicationStatus.Rejected;
}
