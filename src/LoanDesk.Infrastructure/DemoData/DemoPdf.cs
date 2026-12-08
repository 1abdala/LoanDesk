using System.Text;

namespace LoanDesk.Infrastructure.DemoData;

/// <summary>
/// Builds a small, valid one-page PDF for the seeded demo applications, so staff can
/// open their documents. The content says it is fictional. ASCII text only, no brackets.
/// </summary>
internal static class DemoPdf
{
    public static byte[] Create(string title)
    {
        var text = $"BT /F1 16 Tf 72 760 Td ({title}) Tj /F1 11 Tf 0 -28 Td " +
                   "(Fictional demo document - LoanDesk portfolio project. Not a real company record.) Tj ET";

        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {text.Length} >>\nstream\n{text}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        ];

        // A PDF ends with a cross-reference table giving the byte offset of each object.
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length); // ASCII only, so characters = bytes
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xrefOffset = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            pdf.Append($"{offset:D10} 00000 n \n");
        }
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");

        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
