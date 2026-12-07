namespace LoanDesk.Domain.Common;

/// <summary>
/// The request breaks a business rule about the data itself
/// (missing comment, missing required fields, too many documents).
/// The API maps this to HTTP 400 Bad Request.
/// </summary>
public sealed class DomainValidationException : Exception
{
    public DomainValidationException(IReadOnlyList<string> errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }

    public DomainValidationException(string error)
        : this([error])
    {
    }

    public IReadOnlyList<string> Errors { get; }
}
