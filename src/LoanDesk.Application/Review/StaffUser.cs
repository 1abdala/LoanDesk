namespace LoanDesk.Application.Review;

/// <summary>
/// A bank employee and the staff roles they hold. One person can be both
/// (e.g. officerapprover); what they may see depends on the combination.
/// </summary>
public sealed record StaffUser(string UserId, bool IsLoanOfficer, bool IsApprover);
