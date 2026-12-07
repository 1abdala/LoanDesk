namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// Everything that can happen to an application. Create starts the lifecycle;
/// the others are the transitions T1-T8 in docs/process-flow.md.
/// </summary>
public enum LoanAction
{
    Create,
    Submit,
    StartReview,
    RequestInfo,
    Resubmit,
    Recommend,
    Approve,
    Reject,
    ReturnForReview
}
