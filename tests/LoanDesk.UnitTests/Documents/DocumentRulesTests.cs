using LoanDesk.Application.Documents;

namespace LoanDesk.UnitTests.Documents;

public class DocumentRulesTests
{
    [Theory]
    [InlineData("statement.pdf", "statement.pdf")]
    [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
    [InlineData("..\\..\\Windows\\x.pdf", "x.pdf")]
    [InlineData("C:\\Users\\aminah\\Desktop\\Penyata 2025.pdf", "Penyata 2025.pdf")]
    [InlineData("  spaced.pdf  ", "spaced.pdf")]
    [InlineData("quote\".pdf", "quote.pdf")]
    [InlineData("tab\tname.pdf", "tabname.pdf")]
    [InlineData("", "document.pdf")]
    [InlineData(null, "document.pdf")]
    [InlineData("..", "document.pdf")]
    [InlineData("folder/", "document.pdf")]
    public void File_name_is_sanitized(string? input, string expected)
    {
        Assert.Equal(expected, DocumentRules.SanitizeFileName(input));
    }

    [Fact]
    public void Very_long_file_name_is_shortened_to_255_characters_keeping_the_extension()
    {
        var result = DocumentRules.SanitizeFileName(new string('a', 300) + ".pdf");

        Assert.Equal(255, result.Length);
        Assert.EndsWith(".pdf", result);
    }

    [Theory]
    [InlineData("%PDF-1.7 rest of file", true)]
    [InlineData("%PDF-", true)]
    [InlineData("%PDF", false)]          // too short
    [InlineData(" %PDF-1.7", false)]     // must be at the very start
    [InlineData("PK\u0003\u0004", false)] // ZIP / Word document
    [InlineData("", false)]
    public void Pdf_signature_is_checked(string start, bool expected)
    {
        Assert.Equal(expected, DocumentRules.HasPdfSignature(System.Text.Encoding.Latin1.GetBytes(start)));
    }
}
