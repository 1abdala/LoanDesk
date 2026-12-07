using LoanDesk.Domain.Common;

namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// One line of the audit trail (FR-60). Created only by <see cref="LoanApplication"/>
/// and never changed afterwards: every property has a private setter.
/// </summary>
public sealed class AuditEntry
{
    private AuditEntry() { } // for EF Core

    internal AuditEntry(
        LoanAction action,
        ApplicationStatus? fromStatus,
        ApplicationStatus toStatus,
        Actor actor,
        string? comment,
        Recommendation? recommendation,
        DateTime occurredAtUtc)
    {
        Id = Guid.CreateVersion7();
        Action = action;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        UserId = actor.UserId;
        UserRole = actor.Role;
        Comment = comment;
        Recommendation = recommendation;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }
    public LoanAction Action { get; private set; }
    public ApplicationStatus? FromStatus { get; private set; } // null for Create
    public ApplicationStatus ToStatus { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public UserRole UserRole { get; private set; }
    public string? Comment { get; private set; }
    public Recommendation? Recommendation { get; private set; } // set for Recommend only
    public DateTime OccurredAtUtc { get; private set; }
}
