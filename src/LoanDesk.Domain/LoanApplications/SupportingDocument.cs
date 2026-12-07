namespace LoanDesk.Domain.LoanApplications;

/// <summary>
/// Metadata of an uploaded PDF. The file itself is stored by Infrastructure
/// under <see cref="StoredFileName"/>, a generated name (never the user's file name).
/// </summary>
public sealed class SupportingDocument
{
    private SupportingDocument() { } // for EF Core

    internal SupportingDocument(string originalFileName, string storedFileName, long sizeBytes, DateTime uploadedAtUtc)
    {
        Id = Guid.CreateVersion7();
        OriginalFileName = originalFileName;
        StoredFileName = storedFileName;
        SizeBytes = sizeBytes;
        UploadedAtUtc = uploadedAtUtc;
    }

    public Guid Id { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public DateTime UploadedAtUtc { get; private set; }
}
