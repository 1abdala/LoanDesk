namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// The bank's eligibility rules (FR-50 - FR-54). Defined here so that Submit and
/// Resubmit cannot run without them; implemented in the Application layer, where
/// the thresholds come from configuration.
/// </summary>
public interface IEligibilityPolicy
{
    /// <summary>
    /// Returns a message for every rule the details break (empty if eligible).
    /// Fields that are still empty are skipped; they are reported as missing instead.
    /// </summary>
    IReadOnlyList<string> Check(LoanApplicationDetails details, DateTime submittedAtUtc);
}
