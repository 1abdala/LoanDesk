using System.ComponentModel.DataAnnotations;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Review;

/// <summary>Filters for the officer review queue (US-07 / FR-20). Dates are Malaysian dates.</summary>
public sealed record ReviewQueueFilter : IValidatableObject
{
    public ApplicationStatus? Status { get; init; }

    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true)]
    public decimal? MinAmount { get; init; }

    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true)]
    public decimal? MaxAmount { get; init; }

    public DateOnly? SubmittedFrom { get; init; }
    public DateOnly? SubmittedTo { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20; // NFR-21

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Status == ApplicationStatus.Draft)
            yield return new ValidationResult("Draft applications are not visible to staff.", [nameof(Status)]);
        if (MinAmount > MaxAmount)
            yield return new ValidationResult("MinAmount must not be greater than MaxAmount.", [nameof(MinAmount)]);
        if (SubmittedFrom > SubmittedTo)
            yield return new ValidationResult("SubmittedFrom must not be after SubmittedTo.", [nameof(SubmittedFrom)]);
    }
}

/// <summary>Paging for the approver queue (US-10 / FR-30). The status is always Pending Approval.</summary>
public sealed record ApprovalQueueFilter
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20; // NFR-21
}

public sealed record ReviewQueueItem(
    Guid Id,
    string? CompanyName,
    decimal? RequestedAmount,
    int? TenureMonths,
    ApplicationStatus Status,
    Recommendation? Recommendation,
    DateTime? SubmittedAtUtc,
    DateTime LastUpdatedAtUtc);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (TotalCount + PageSize - 1) / PageSize;
}

public sealed record RequestInfoRequest(
    [Required(ErrorMessage = "A comment is required."), MaxLength(2000)] string Comment);

public sealed record RecommendRequest(
    [Required(ErrorMessage = "Choose Approve or Reject.")] Recommendation? Recommendation,
    [Required(ErrorMessage = "A comment is required."), MaxLength(2000)] string Comment);

/// <summary>Approve or reject (T6, T7). Wording from UAT-30.</summary>
public sealed record DecisionRequest(
    [Required(ErrorMessage = "A reason is required."), MaxLength(2000)] string Reason);

/// <summary>Return for review (T8). Wording from UAT-28.</summary>
public sealed record ReturnForReviewRequest(
    [Required(ErrorMessage = "A comment is required."), MaxLength(2000)] string Comment);

/// <summary>What a staff member sees when opening an application.</summary>
public sealed record StaffApplicationResponse(
    Guid Id,
    ApplicationStatus Status,
    string ApplicantId,
    string? CompanyName,
    string? SsmRegistrationNumber,
    DateOnly? DateOfIncorporation,
    string? Industry,
    decimal? AnnualRevenue,
    decimal? RequestedAmount,
    string? Purpose,
    int? TenureMonths,
    IReadOnlyList<DocumentResponse> Documents,
    Recommendation? Recommendation,
    string? RecommendedByUserId,
    IReadOnlyList<LoanAction> AvailableActions,
    DateTime? SubmittedAtUtc,
    DateTime LastUpdatedAtUtc,
    int Version);
