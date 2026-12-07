namespace LoanDesk.Application.Common;

/// <summary>
/// The resource does not exist, or the caller may not know that it exists
/// (another applicant's application, A-15). The API maps this to HTTP 404.
/// </summary>
public sealed class NotFoundException(string message) : Exception(message);
