namespace LoanDesk.Application.Common;

/// <summary>
/// Input that fails a check the Application layer makes itself (e.g. an uploaded
/// file that is not a PDF). The API maps this to HTTP 400 with the field name.
/// </summary>
public sealed class RequestValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
