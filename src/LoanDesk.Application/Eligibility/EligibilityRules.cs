using System.Globalization;
using LoanDesk.Application.Common;
using LoanDesk.Domain.LoanApplications;
using Microsoft.Extensions.Options;

namespace LoanDesk.Application.Eligibility;

/// <summary>
/// FR-50 - FR-54: the bank's eligibility rules. All limits are inclusive.
/// Every failed rule is returned, not only the first one.
/// </summary>
public sealed class EligibilityRules(IOptions<EligibilityOptions> options) : IEligibilityPolicy
{
    private readonly EligibilityOptions _limits = options.Value;

    public IReadOnlyList<string> Check(LoanApplicationDetails details, DateTime submittedAtUtc)
    {
        var failures = new List<string>();

        // FR-50: requested amount within the configured range.
        if (details.RequestedAmount is { } amount
            && (amount < _limits.MinRequestedAmount || amount > _limits.MaxRequestedAmount))
        {
            failures.Add($"Requested amount must be between {Ringgit(_limits.MinRequestedAmount)} and {Ringgit(_limits.MaxRequestedAmount)}.");
        }

        // FR-52: tenure within the configured range.
        if (details.TenureMonths is { } tenure
            && (tenure < _limits.MinTenureMonths || tenure > _limits.MaxTenureMonths))
        {
            failures.Add($"Tenure must be between {_limits.MinTenureMonths} and {_limits.MaxTenureMonths} months.");
        }

        // FR-51: company age on the submission date (Malaysia time).
        // Incorporated exactly N years ago passes; one day later fails.
        if (details.DateOfIncorporation is { } incorporated)
        {
            var submissionDate = BusinessClock.MalaysiaDate(submittedAtUtc);
            var latestAllowed = submissionDate.AddYears(-_limits.MinYearsInBusiness);
            if (incorporated > latestAllowed)
            {
                failures.Add($"Company must have been trading for at least {_limits.MinYearsInBusiness} years.");
            }
        }

        return failures;
    }

    private static string Ringgit(decimal amount) =>
        "RM " + amount.ToString("#,##0.##", CultureInfo.InvariantCulture);
}
