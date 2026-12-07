namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// The data the applicant fills in. Every field is optional while the
/// application is a draft; completeness is checked when it is submitted.
/// Format checks (e.g. positive amount) are done by request validation.
/// </summary>
public sealed record LoanApplicationDetails(
    string? CompanyName,
    string? SsmRegistrationNumber,
    DateOnly? DateOfIncorporation,
    string? Industry,
    decimal? AnnualRevenue,
    decimal? RequestedAmount,
    string? Purpose,
    int? TenureMonths)
{
    public static LoanApplicationDetails Empty { get; } =
        new(null, null, null, null, null, null, null, null);

    /// <summary>Names of required fields that are still empty.</summary>
    public IReadOnlyList<string> MissingRequiredFields()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(CompanyName)) missing.Add(nameof(CompanyName));
        if (string.IsNullOrWhiteSpace(SsmRegistrationNumber)) missing.Add(nameof(SsmRegistrationNumber));
        if (DateOfIncorporation is null) missing.Add(nameof(DateOfIncorporation));
        if (string.IsNullOrWhiteSpace(Industry)) missing.Add(nameof(Industry));
        if (AnnualRevenue is null) missing.Add(nameof(AnnualRevenue));
        if (RequestedAmount is null) missing.Add(nameof(RequestedAmount));
        if (string.IsNullOrWhiteSpace(Purpose)) missing.Add(nameof(Purpose));
        if (TenureMonths is null) missing.Add(nameof(TenureMonths));
        return missing;
    }
}
