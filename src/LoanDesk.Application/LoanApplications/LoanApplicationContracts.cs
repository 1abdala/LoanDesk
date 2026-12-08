using System.ComponentModel.DataAnnotations;
using LoanDesk.Application.Timeline;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.LoanApplications;

/// <summary>
/// Create/update a draft. Every field is optional (US-02 #3), but a value that is
/// given must have the right format (US-02 #4). Business limits such as the
/// RM 20,000 minimum are eligibility rules, checked at submission instead.
/// </summary>
public sealed record SaveDraftRequest : IValidatableObject
{
    [MaxLength(200)]
    public string? CompanyName { get; init; }

    /// <summary>New-format SSM registration number: 12 digits, e.g. 202001012345.</summary>
    [RegularExpression(@"^\d{12}$", ErrorMessage = "SSM registration number must be 12 digits.")]
    public string? SsmRegistrationNumber { get; init; }

    public DateOnly? DateOfIncorporation { get; init; }

    [MaxLength(100)]
    public string? Industry { get; init; }

    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Annual revenue cannot be negative.")]
    public decimal? AnnualRevenue { get; init; }

    [Range(typeof(decimal), "0.01", "1000000000000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Requested amount must be greater than zero.")]
    public decimal? RequestedAmount { get; init; }

    [MaxLength(1000)]
    public string? Purpose { get; init; }

    [Range(1, 600, ErrorMessage = "Tenure must be between 1 and 600 months.")]
    public int? TenureMonths { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Compared with the UTC date: a one-day tolerance is fine for a plausibility check.
        if (DateOfIncorporation > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
        {
            yield return new ValidationResult(
                "Date of incorporation cannot be in the future.", [nameof(DateOfIncorporation)]);
        }

        if (decimal.Round(RequestedAmount ?? 0, 2) != (RequestedAmount ?? 0))
        {
            yield return new ValidationResult(
                "Requested amount can have at most 2 decimal places.", [nameof(RequestedAmount)]);
        }
    }

    public LoanApplicationDetails ToDetails() => new(
        Trim(CompanyName), Trim(SsmRegistrationNumber), DateOfIncorporation, Trim(Industry),
        AnnualRevenue, RequestedAmount, Trim(Purpose), TenureMonths);

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record SubmitRequest([MaxLength(2000)] string? Comment);

public sealed record DocumentResponse(Guid Id, string FileName, long SizeBytes, DateTime UploadedAtUtc);

/// <summary>An open file stream plus the name to offer in the browser's download dialog.</summary>
public sealed record DocumentDownload(Stream Content, string FileName);

public sealed record LoanApplicationResponse(
    Guid Id,
    ApplicationStatus Status,
    string? CompanyName,
    string? SsmRegistrationNumber,
    DateOnly? DateOfIncorporation,
    string? Industry,
    decimal? AnnualRevenue,
    decimal? RequestedAmount,
    string? Purpose,
    int? TenureMonths,
    IReadOnlyList<DocumentResponse> Documents,
    bool CanEdit,
    bool CanSubmit,
    DateTime CreatedAtUtc,
    DateTime LastUpdatedAtUtc,
    string? MessageFromBank)
{
    public static LoanApplicationResponse From(LoanApplication a) => new(
        a.Id, a.Status,
        a.Details.CompanyName, a.Details.SsmRegistrationNumber, a.Details.DateOfIncorporation, a.Details.Industry,
        a.Details.AnnualRevenue, a.Details.RequestedAmount, a.Details.Purpose, a.Details.TenureMonths,
        a.Documents.OrderBy(d => d.UploadedAtUtc)
            .Select(d => new DocumentResponse(d.Id, d.OriginalFileName, d.SizeBytes, d.UploadedAtUtc))
            .ToList(),
        CanEdit: LoanApplicationStateMachine.IsEditable(a.Status),
        CanSubmit: LoanApplicationStateMachine.CanApply(a.Status, LoanAction.Submit)
                   || LoanApplicationStateMachine.CanApply(a.Status, LoanAction.Resubmit),
        a.CreatedAtUtc, a.LastUpdatedAtUtc,
        ApplicantView.MessageFromBank(a));
}

/// <summary>One row in "My applications" (US-05 #1).</summary>
public sealed record LoanApplicationSummary(
    Guid Id,
    string? CompanyName,
    decimal? RequestedAmount,
    ApplicationStatus Status,
    DateTime LastUpdatedAtUtc);
