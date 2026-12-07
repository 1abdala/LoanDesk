using System.Text.RegularExpressions;
using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;

namespace LoanDesk.Infrastructure.Storage;

/// <summary>
/// Stores files in a folder outside wwwroot, so they can never be downloaded
/// directly - only through the API, which checks who is asking (NFR-05).
/// </summary>
internal sealed partial class LocalDiskDocumentStorage(string rootPath) : IDocumentStorage
{
    public async Task SaveAsync(string storedFileName, Stream content, CancellationToken cancellationToken)
    {
        var path = PathFor(storedFileName);
        Directory.CreateDirectory(rootPath);

        // CreateNew: never overwrite an existing file.
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            bufferSize: 81920, useAsync: true);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task<Stream> OpenReadAsync(string storedFileName, CancellationToken cancellationToken)
    {
        var path = PathFor(storedFileName);
        if (!File.Exists(path))
        {
            throw new NotFoundException("Document file not found.");
        }

        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storedFileName, CancellationToken cancellationToken)
    {
        // File.Delete ignores a missing file but throws if the folder is missing (BUG-002),
        // so check first: "already gone" is the result the caller wants either way.
        var path = PathFor(storedFileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Defence in depth: even though only generated names are passed in, refuse
    /// anything that is not exactly "32 hex characters + .pdf", so a path such as
    /// "../../appsettings.json" can never reach the file system.
    /// </summary>
    private string PathFor(string storedFileName) =>
        StoredNamePattern().IsMatch(storedFileName)
            ? Path.Combine(rootPath, storedFileName)
            : throw new ArgumentException($"Invalid stored file name '{storedFileName}'.", nameof(storedFileName));

    [GeneratedRegex(@"^[0-9a-f]{32}\.pdf\z")]
    private static partial Regex StoredNamePattern();
}
