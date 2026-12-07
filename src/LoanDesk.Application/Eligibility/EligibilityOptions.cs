using System.ComponentModel.DataAnnotations;

namespace LoanDesk.Application.Eligibility;

/// <summary>
/// Thresholds from the "Eligibility" section of appsettings.json (FR-53).
/// Changing them needs a restart, not a code change.
/// </summary>
public sealed class EligibilityOptions
{
    public const string SectionName = "Eligibility";

    [Range(typeof(decimal), "0.01", "1000000000", ParseLimitsInInvariantCulture = true)]
    public decimal MinRequestedAmount { get; init; }

    [Range(typeof(decimal), "0.01", "1000000000", ParseLimitsInInvariantCulture = true)]
    public decimal MaxRequestedAmount { get; init; }

    [Range(0, 100)]
    public int MinYearsInBusiness { get; init; }

    [Range(1, 600)]
    public int MinTenureMonths { get; init; }

    [Range(1, 600)]
    public int MaxTenureMonths { get; init; }
}
