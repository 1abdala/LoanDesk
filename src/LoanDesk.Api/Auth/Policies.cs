using LoanDesk.Domain.Common;

namespace LoanDesk.Api.Auth;

/// <summary>
/// Named authorization policies. Endpoints use [Authorize(Policy = Policies.X)],
/// so the rule for "who is a loan officer" is defined once, in AuthSetup.
/// Role names come from the UserRole enum in the domain.
/// </summary>
public static class Policies
{
    public const string Applicant = nameof(UserRole.Applicant);
    public const string LoanOfficer = nameof(UserRole.LoanOfficer);
    public const string Approver = nameof(UserRole.Approver);
    public const string Admin = nameof(UserRole.Admin);

    /// <summary>Loan Officers and Approvers (dashboard, documents).</summary>
    public const string Staff = "Staff";
}
