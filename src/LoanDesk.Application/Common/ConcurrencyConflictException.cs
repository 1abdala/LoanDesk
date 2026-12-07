namespace LoanDesk.Application.Common;

/// <summary>
/// Someone else changed the same application between our load and our save.
/// The API maps this to HTTP 409; the user reloads and tries again.
/// </summary>
public sealed class ConcurrencyConflictException(Exception inner)
    : Exception("The application was changed by someone else. Please reload it and try again.", inner);
