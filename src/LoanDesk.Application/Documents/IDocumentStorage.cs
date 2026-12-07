namespace LoanDesk.Application.Documents;

/// <summary>
/// Where uploaded files are kept. Local disk in development; can be replaced by
/// Azure Blob Storage without changing the Application layer.
/// Callers always pass the generated stored name, never the user's file name.
/// </summary>
public interface IDocumentStorage
{
    Task SaveAsync(string storedFileName, Stream content, CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(string storedFileName, CancellationToken cancellationToken);

    /// <summary>Deletes the file if it exists.</summary>
    Task DeleteAsync(string storedFileName, CancellationToken cancellationToken);
}
