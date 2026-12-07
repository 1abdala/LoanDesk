namespace LoanDesk.Domain.Common;

/// <summary>
/// The request is well-formed but conflicts with the current state of the
/// application (invalid transition, locked for editing, four-eyes rule).
/// The API maps this to HTTP 409 Conflict.
/// </summary>
public sealed class DomainConflictException(string message) : Exception(message);
