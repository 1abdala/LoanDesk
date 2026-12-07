using System.Text;

namespace LoanDesk.Application.Documents;

/// <summary>Upload rules from A-05 / FR-12 / NFR-05. The 5-document limit is in the domain.</summary>
public static class DocumentRules
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB = 5,242,880 bytes

    /// <summary>
    /// Limit for the whole HTTP request. Larger than one file so that a slightly
    /// too large file still gets the friendly "Maximum file size" message.
    /// </summary>
    public const long MaxRequestBytes = 8 * 1024 * 1024;

    public const string TooLarge = "Maximum file size is 5 MB.";
    public const string NotPdf = "Only PDF files are allowed.";
    public const string Empty = "The file is empty.";

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    /// <summary>
    /// Every PDF starts with "%PDF-". Checking the content, not just the extension,
    /// rejects e.g. a Word document renamed to .pdf.
    /// </summary>
    public static bool HasPdfSignature(ReadOnlySpan<byte> content) => content.StartsWith(PdfSignature);

    /// <summary>
    /// The original name is only displayed and used for downloads. Remove any
    /// folder part ("../../x.pdf" becomes "x.pdf") and control characters.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        var name = (fileName ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];

        var cleaned = new StringBuilder(name.Length);
        foreach (var c in name.Where(c => !char.IsControl(c) && c != '"'))
        {
            cleaned.Append(c);
        }

        var result = cleaned.ToString().Trim();
        if (result.Length == 0 || result.Trim('.').Length == 0)
        {
            return "document.pdf";
        }

        // Fit the 255-character database column, keeping the extension.
        if (result.Length > 255)
        {
            var extension = Path.GetExtension(result);
            result = result[..(255 - extension.Length)] + extension;
        }

        return result;
    }
}
