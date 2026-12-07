using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.UnitTests.Domain;

public class LoanApplicationStateMachineTests
{
    // Written out by hand from docs/process-flow.md section 3.2 - deliberately
    // NOT read from the production table, so a wrong row there makes tests fail.
    private static readonly (ApplicationStatus From, LoanAction Action, ApplicationStatus To)[] ExpectedValid =
    [
        (ApplicationStatus.Draft,           LoanAction.Submit,          ApplicationStatus.Submitted),       // T1
        (ApplicationStatus.Submitted,       LoanAction.StartReview,     ApplicationStatus.UnderReview),     // T2
        (ApplicationStatus.UnderReview,     LoanAction.RequestInfo,     ApplicationStatus.InfoRequested),   // T3
        (ApplicationStatus.InfoRequested,   LoanAction.Resubmit,        ApplicationStatus.Submitted),       // T4
        (ApplicationStatus.UnderReview,     LoanAction.Recommend,       ApplicationStatus.PendingApproval), // T5
        (ApplicationStatus.PendingApproval, LoanAction.Approve,         ApplicationStatus.Approved),        // T6
        (ApplicationStatus.PendingApproval, LoanAction.Reject,          ApplicationStatus.Rejected),        // T7
        (ApplicationStatus.PendingApproval, LoanAction.ReturnForReview, ApplicationStatus.UnderReview),     // T8
    ];

    public static TheoryData<ApplicationStatus, LoanAction, ApplicationStatus> ValidTransitions()
    {
        var data = new TheoryData<ApplicationStatus, LoanAction, ApplicationStatus>();
        foreach (var (from, action, to) in ExpectedValid) data.Add(from, action, to);
        return data;
    }

    /// <summary>Every status x action combination that is not in the table (7 x 9 - 8 = 55 cases).</summary>
    public static TheoryData<ApplicationStatus, LoanAction> InvalidTransitions()
    {
        var data = new TheoryData<ApplicationStatus, LoanAction>();
        foreach (var from in Enum.GetValues<ApplicationStatus>())
        foreach (var action in Enum.GetValues<LoanAction>())
        {
            if (!ExpectedValid.Any(t => t.From == from && t.Action == action)) data.Add(from, action);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(ValidTransitions))]
    public void Valid_transition_leads_to_expected_status(ApplicationStatus from, LoanAction action, ApplicationStatus expectedTo)
    {
        Assert.True(LoanApplicationStateMachine.CanApply(from, action));
        Assert.Equal(expectedTo, LoanApplicationStateMachine.GetTransition(from, action).To);
    }

    [Theory]
    [MemberData(nameof(InvalidTransitions))]
    public void Invalid_transition_is_refused_with_conflict(ApplicationStatus from, LoanAction action)
    {
        Assert.False(LoanApplicationStateMachine.CanApply(from, action));
        Assert.Throws<DomainConflictException>(() => LoanApplicationStateMachine.GetTransition(from, action));
    }

    [Fact]
    public void Table_contains_exactly_the_eight_documented_transitions()
    {
        Assert.Equal(ExpectedValid.Length, LoanApplicationStateMachine.Transitions.Count);
    }

    [Theory]
    [InlineData(LoanAction.Submit, false)]
    [InlineData(LoanAction.StartReview, false)]
    [InlineData(LoanAction.Resubmit, false)]
    [InlineData(LoanAction.RequestInfo, true)]
    [InlineData(LoanAction.Recommend, true)]
    [InlineData(LoanAction.Approve, true)]
    [InlineData(LoanAction.Reject, true)]
    [InlineData(LoanAction.ReturnForReview, true)]
    public void Comment_requirement_matches_process_flow(LoanAction action, bool expectedRequired)
    {
        var transition = LoanApplicationStateMachine.Transitions.Single(t => t.Action == action);
        Assert.Equal(expectedRequired, transition.CommentRequired);
    }

    [Theory]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    public void Final_statuses_allow_no_actions(ApplicationStatus status)
    {
        Assert.True(LoanApplicationStateMachine.IsFinal(status));
        Assert.Empty(LoanApplicationStateMachine.AllowedActions(status));
    }

    [Fact]
    public void Under_review_allows_request_info_and_recommend_only()
    {
        Assert.Equal(
            [LoanAction.RequestInfo, LoanAction.Recommend],
            LoanApplicationStateMachine.AllowedActions(ApplicationStatus.UnderReview));
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft, true)]
    [InlineData(ApplicationStatus.InfoRequested, true)]
    [InlineData(ApplicationStatus.Submitted, false)]
    [InlineData(ApplicationStatus.UnderReview, false)]
    [InlineData(ApplicationStatus.PendingApproval, false)]
    [InlineData(ApplicationStatus.Approved, false)]
    [InlineData(ApplicationStatus.Rejected, false)]
    public void Only_draft_and_info_requested_are_editable(ApplicationStatus status, bool expected)
    {
        Assert.Equal(expected, LoanApplicationStateMachine.IsEditable(status));
    }
}
