namespace LoanDesk.Domain.Common;

/// <summary>
/// The user performing an action, as recorded in the audit trail.
/// </summary>
public sealed record Actor
{
    public Actor(string userId, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("User id is required.", nameof(userId));
        }

        UserId = userId;
        Role = role;
    }

    public string UserId { get; }
    public UserRole Role { get; }
}
