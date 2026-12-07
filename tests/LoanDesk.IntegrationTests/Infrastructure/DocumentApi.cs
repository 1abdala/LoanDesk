using System.Net.Http.Headers;
using System.Text;

namespace LoanDesk.IntegrationTests.Infrastructure;

public static class DocumentApi
{
    /// <summary>Bytes that start like a real PDF, padded to the requested size.</summary>
    public static byte[] Pdf(int sizeBytes = 1024)
    {
        var bytes = new byte[sizeBytes];
        Encoding.ASCII.GetBytes("%PDF-1.4\n").CopyTo(bytes, 0);
        return bytes;
    }

    /// <summary>Sends a multipart/form-data upload, exactly like a browser form with a file field.</summary>
    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid applicationId, string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        return client.PostAsync($"/api/my/applications/{applicationId}/documents", form);
    }

    public static async Task UploadPdfAsync(HttpClient client, Guid applicationId)
    {
        var response = await UploadAsync(client, applicationId, "financial-statement.pdf", Pdf());
        response.EnsureSuccessStatusCode();
    }
}
