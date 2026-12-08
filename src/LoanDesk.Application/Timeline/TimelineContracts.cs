using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.Application.Timeline;

/// <summary>One audit entry as staff see it (US-12): everything, including internal comments.</summary>
public sealed record StaffTimelineEntry(
    Guid Id,
    LoanAction Action,
    ApplicationStatus? FromStatus,
    ApplicationStatus ToStatus,
    string UserId,
    string? UserEmail,
    UserRole UserRole,
    Recommendation? Recommendation,
    string? Comment,
    DateTime OccurredAtUtc);

/// <summary>
/// One audit entry as the applicant sees it (A-16): the status change, who acted
/// ("You" or "Bank", never a staff member's name) and only the messages meant for them.
/// </summary>
public sealed record ApplicantTimelineEntry(
    LoanAction Action,
    ApplicationStatus? FromStatus,
    ApplicationStatus ToStatus,
    string Actor,
    string? Message,
    DateTime OccurredAtUtc);
