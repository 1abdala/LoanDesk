using LoanDesk.Domain.Common;

namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// Aggregate root for an SME loan application. All changes go through its
/// methods, which enforce the state machine and write the audit trail.
/// </summary>
public sealed class LoanApplication
{
    public const int MaxDocuments = 5; // A-05

    private readonly List<SupportingDocument> _documents = [];
    private readonly List<AuditEntry> _auditEntries = [];

    private LoanApplication() { } // for EF Core

    private LoanApplication(string applicantId, LoanApplicationDetails details, DateTime utcNow)
    {
        Id = Guid.CreateVersion7();
        ApplicantId = applicantId;
        Details = details;
        Status = ApplicationStatus.Draft;
        CreatedAtUtc = utcNow;
        LastUpdatedAtUtc = utcNow;
    }

    public Guid Id { get; private set; }
    public string ApplicantId { get; private set; } = string.Empty;
    public LoanApplicationDetails Details { get; private set; } = LoanApplicationDetails.Empty;
    public ApplicationStatus Status { get; private set; }
    public Recommendation? Recommendation { get; private set; }
    public string? RecommendedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime LastUpdatedAtUtc { get; private set; }

    /// <summary>First submission (T1). Not changed by resubmission, so the queue stays first come, first served.</summary>
    public DateTime? SubmittedAtUtc { get; private set; }

    /// <summary>
    /// Increased on every change. Used as an optimistic concurrency token: if two users
    /// change the same application at the same time, the second save is refused.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>Time of the final decision (T6/T7).</summary>
    public DateTime? DecidedAtUtc { get; private set; }

    /// <summary>
    /// Dashboard metrics (FR-71, process-flow.md section 4), recorded once at the final decision.
    /// Total = decision - first submission. Bank processing = total - time in Info Requested.
    /// Stored as numbers so the dashboard can average them in SQL (FR-72).
    /// </summary>
    public double? TotalProcessingDays { get; private set; }

    public double? BankProcessingDays { get; private set; }

    public IReadOnlyCollection<SupportingDocument> Documents => _documents.AsReadOnly();
    public IReadOnlyCollection<AuditEntry> AuditEntries => _auditEntries.AsReadOnly();

    // ----- Applicant actions -------------------------------------------------

    public static LoanApplication CreateDraft(Actor applicant, LoanApplicationDetails details, DateTime utcNow)
    {
        var application = new LoanApplication(applicant.UserId, details, utcNow);
        application._auditEntries.Add(new AuditEntry(
            LoanAction.Create, fromStatus: null, ApplicationStatus.Draft, applicant,
            comment: null, recommendation: null, utcNow));
        return application;
    }

    public void UpdateDetails(LoanApplicationDetails details, DateTime utcNow)
    {
        EnsureEditable();
        Details = details;
        Touch(utcNow);
    }

    public SupportingDocument AddDocument(string originalFileName, string storedFileName, long sizeBytes, DateTime utcNow)
    {
        EnsureEditable();
        if (_documents.Count >= MaxDocuments)
        {
            throw new DomainValidationException($"Maximum {MaxDocuments} documents per application.");
        }

        var document = new SupportingDocument(originalFileName, storedFileName, sizeBytes, utcNow);
        _documents.Add(document);
        Touch(utcNow);
        return document;
    }

    public void RemoveDocument(Guid documentId, DateTime utcNow)
    {
        EnsureEditable();
        var document = _documents.SingleOrDefault(d => d.Id == documentId)
            ?? throw new DomainValidationException("Document not found on this application.");
        _documents.Remove(document);
        Touch(utcNow);
    }

    /// <summary>T1. Requires complete details, at least one document and passing eligibility rules.</summary>
    public void Submit(Actor applicant, IEligibilityPolicy eligibility, DateTime utcNow)
    {
        ApplyTransition(LoanAction.Submit, applicant, comment: null, utcNow,
            guard: () => EnsureReadyForSubmission(eligibility, utcNow));
        SubmittedAtUtc ??= utcNow;
    }

    /// <summary>T4. Same checks as Submit (A-10).</summary>
    public void Resubmit(Actor applicant, IEligibilityPolicy eligibility, string? comment, DateTime utcNow) =>
        ApplyTransition(LoanAction.Resubmit, applicant, comment, utcNow,
            guard: () => EnsureReadyForSubmission(eligibility, utcNow));

    // ----- Loan Officer actions ----------------------------------------------

    /// <summary>T2.</summary>
    public void StartReview(Actor officer, DateTime utcNow) =>
        ApplyTransition(LoanAction.StartReview, officer, comment: null, utcNow);

    /// <summary>T3.</summary>
    public void RequestInformation(Actor officer, string? comment, DateTime utcNow) =>
        ApplyTransition(LoanAction.RequestInfo, officer, comment, utcNow);

    /// <summary>T5.</summary>
    public void Recommend(Actor officer, Recommendation recommendation, string? comment, DateTime utcNow)
    {
        ApplyTransition(LoanAction.Recommend, officer, comment, utcNow, recommendation: recommendation);
        Recommendation = recommendation;
        RecommendedByUserId = officer.UserId;
    }

    // ----- Approver actions --------------------------------------------------

    /// <summary>T6.</summary>
    public void Approve(Actor approver, string? reason, DateTime utcNow)
    {
        ApplyTransition(LoanAction.Approve, approver, reason, utcNow, guard: () => EnsureNotRecommender(approver, FinalDecisionMessage));
        RecordProcessingTimes(utcNow);
    }

    /// <summary>T7.</summary>
    public void Reject(Actor approver, string? reason, DateTime utcNow)
    {
        ApplyTransition(LoanAction.Reject, approver, reason, utcNow, guard: () => EnsureNotRecommender(approver, FinalDecisionMessage));
        RecordProcessingTimes(utcNow);
    }

    /// <summary>
    /// T8. Clears the recommendation so the officer must recommend again. The recommender
    /// cannot return their own recommendation either (A-04): no approver action is theirs to take.
    /// </summary>
    public void ReturnForReview(Actor approver, string? comment, DateTime utcNow)
    {
        ApplyTransition(LoanAction.ReturnForReview, approver, comment, utcNow,
            guard: () => EnsureNotRecommender(approver, "The user who recommended an application cannot return it for review."));
        Recommendation = null;
        RecommendedByUserId = null;
    }

    // ----- Rules -------------------------------------------------------------

    /// <summary>
    /// The one place where Status changes. Order of checks:
    /// 1. is the transition allowed from the current status (409),
    /// 2. is a required comment present (400),
    /// 3. action-specific guard.
    /// Nothing is changed until all checks pass, so a failed action leaves no audit entry.
    /// </summary>
    private void ApplyTransition(
        LoanAction action,
        Actor actor,
        string? comment,
        DateTime utcNow,
        Action? guard = null,
        Recommendation? recommendation = null)
    {
        var transition = LoanApplicationStateMachine.GetTransition(Status, action);

        var trimmedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (transition.CommentRequired && trimmedComment is null)
        {
            throw new DomainValidationException("A comment or reason is required for this action.");
        }

        guard?.Invoke();

        var fromStatus = Status;
        Status = transition.To;
        Touch(utcNow);
        _auditEntries.Add(new AuditEntry(
            action, fromStatus, Status, actor, trimmedComment, recommendation, utcNow));
    }

    private void RecordProcessingTimes(DateTime decidedAtUtc)
    {
        // SubmittedAtUtc is always set here: Approve and Reject are only reachable after T1.
        var total = decidedAtUtc - SubmittedAtUtc!.Value;
        DecidedAtUtc = decidedAtUtc;
        TotalProcessingDays = total.TotalDays;
        BankProcessingDays = (total - TimeInInfoRequested()).TotalDays;
    }

    /// <summary>
    /// Sum of all periods spent in Info Requested: each starts at an entry that moves the
    /// application into Info Requested (T3) and ends at the next entry (T4, resubmission).
    /// </summary>
    private TimeSpan TimeInInfoRequested()
    {
        var waiting = TimeSpan.Zero;
        DateTime? since = null;
        foreach (var entry in _auditEntries.OrderBy(e => e.OccurredAtUtc)) // loaded rows have no guaranteed order
        {
            if (since is { } start)
            {
                waiting += entry.OccurredAtUtc - start;
                since = null;
            }
            if (entry.ToStatus == ApplicationStatus.InfoRequested)
            {
                since = entry.OccurredAtUtc;
            }
        }
        return waiting;
    }

    private void Touch(DateTime utcNow)
    {
        LastUpdatedAtUtc = utcNow;
        Version++;
    }

    private void EnsureEditable()
    {
        if (!LoanApplicationStateMachine.IsEditable(Status))
        {
            throw new DomainConflictException(
                $"The application cannot be changed while it is in status '{Status}'.");
        }
    }

    /// <summary>Collects every problem at once (US-04 #6): missing fields, eligibility, documents.</summary>
    private void EnsureReadyForSubmission(IEligibilityPolicy eligibility, DateTime utcNow)
    {
        var errors = Details.MissingRequiredFields()
            .Select(field => $"{field} is required.")
            .ToList();

        errors.AddRange(eligibility.Check(Details, utcNow));

        if (_documents.Count == 0)
        {
            errors.Add("At least one supporting document is required.");
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    private const string FinalDecisionMessage =
        "The user who recommended an application cannot make the final decision.";

    /// <summary>A-04 (four-eyes): the latest recommender cannot take any approver action on the application.</summary>
    private void EnsureNotRecommender(Actor approver, string message)
    {
        if (approver.UserId == RecommendedByUserId)
        {
            throw new DomainConflictException(message);
        }
    }
}
