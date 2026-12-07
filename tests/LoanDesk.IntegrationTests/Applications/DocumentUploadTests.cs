using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.Common;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.IntegrationTests.Applications;

/// <summary>US-03, FR-12/13, NFR-05, A-05.</summary>
public class DocumentUploadTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private const string BaseUrl = "/api/my/applications";

    private async Task<(HttpClient Client, Guid ApplicationId)> NewDraftAsync()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var response = await client.PostAsJsonAsync(BaseUrl, new { companyName = "Kedai Maju Sdn Bhd" });
        var created = await response.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options);
        return (client, created!.Id);
    }

    private static async Task<string> FileErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        return Assert.Single(problem!.Errors["File"]);
    }

    private string[] StoredFiles() =>
        Directory.Exists(factory.DocumentStoragePath) ? Directory.GetFiles(factory.DocumentStoragePath) : [];

    [Fact]
    public async Task Valid_pdf_is_stored_under_a_generated_name_and_listed()
    {
        var (client, id) = await NewDraftAsync();

        var response = await DocumentApi.UploadAsync(client, id, "financial-statement.pdf", DocumentApi.Pdf(2_000));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var document = await response.Content.ReadFromJsonAsync<DocumentResponse>(Json.Options);
        Assert.Equal("financial-statement.pdf", document!.FileName);
        Assert.Equal(2_000, document.SizeBytes);

        var application = await client.GetFromJsonAsync<LoanApplicationResponse>($"{BaseUrl}/{id}", Json.Options);
        Assert.Equal([document.Id], application!.Documents.Select(d => d.Id));

        // On disk the file has a generated name, never the user's.
        Assert.DoesNotContain(StoredFiles(), f => f.EndsWith("financial-statement.pdf"));
        Assert.Matches(@"^[0-9a-f]{32}\.pdf$", Path.GetFileName(StoredFiles().Last()));
    }

    [Fact]
    public async Task File_of_exactly_5_mb_is_accepted_and_one_byte_more_is_rejected()
    {
        var (client, id) = await NewDraftAsync();

        var exactly = await DocumentApi.UploadAsync(client, id, "exactly-5mb.pdf", DocumentApi.Pdf((int)DocumentRules.MaxFileSizeBytes));
        var tooLarge = await DocumentApi.UploadAsync(client, id, "too-large.pdf", DocumentApi.Pdf((int)DocumentRules.MaxFileSizeBytes + 1));

        Assert.Equal(HttpStatusCode.Created, exactly.StatusCode);
        Assert.Equal("Maximum file size is 5 MB.", await FileErrorAsync(tooLarge));
    }

    [Theory]
    [InlineData("letter.docx")]          // wrong extension
    [InlineData("statement.pdf.exe")]    // double extension
    public async Task Non_pdf_extension_is_rejected(string fileName)
    {
        var (client, id) = await NewDraftAsync();

        var response = await DocumentApi.UploadAsync(client, id, fileName, DocumentApi.Pdf());

        Assert.Equal("Only PDF files are allowed.", await FileErrorAsync(response));
    }

    [Fact]
    public async Task File_renamed_to_pdf_is_rejected_by_its_content()
    {
        // UAT-09 step 3: a Word document (a ZIP file, starting with "PK") renamed to .pdf.
        var (client, id) = await NewDraftAsync();
        var wordFile = "PK\u0003\u0004 not a pdf"u8.ToArray();

        var response = await DocumentApi.UploadAsync(client, id, "not-really-a-pdf.pdf", wordFile);

        Assert.Equal("Only PDF files are allowed.", await FileErrorAsync(response));
    }

    [Fact]
    public async Task Empty_file_is_rejected()
    {
        var (client, id) = await NewDraftAsync();

        var response = await DocumentApi.UploadAsync(client, id, "empty.pdf", []);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sixth_document_is_rejected_and_not_written_to_disk()
    {
        var (client, id) = await NewDraftAsync();
        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await DocumentApi.UploadAsync(client, id, $"doc{i}.pdf", DocumentApi.Pdf())).StatusCode);
        }
        var filesBefore = StoredFiles().Length;

        var sixth = await DocumentApi.UploadAsync(client, id, "doc6.pdf", DocumentApi.Pdf());

        Assert.Equal(HttpStatusCode.BadRequest, sixth.StatusCode);
        var problem = await sixth.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Maximum 5 documents per application.", problem!.Errors["Application"]);
        Assert.Equal(filesBefore, StoredFiles().Length);
    }

    [Fact]
    public async Task Path_in_the_file_name_is_removed()
    {
        var (client, id) = await NewDraftAsync();

        var response = await DocumentApi.UploadAsync(client, id, "../../appsettings.pdf", DocumentApi.Pdf());

        var document = await response.Content.ReadFromJsonAsync<DocumentResponse>(Json.Options);
        Assert.Equal("appsettings.pdf", document!.FileName);
    }

    [Fact]
    public async Task Upload_after_submission_is_a_conflict()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var response = await client.PostAsJsonAsync(BaseUrl, new
        {
            companyName = "Kedai Maju Sdn Bhd", ssmRegistrationNumber = "202001012345",
            dateOfIncorporation = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-3), industry = "Retail",
            annualRevenue = 850_000m, requestedAmount = 150_000m, purpose = "Delivery van", tenureMonths = 36,
        });
        var id = (await response.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options))!.Id;
        await DocumentApi.UploadPdfAsync(client, id);
        await client.PostAsJsonAsync($"{BaseUrl}/{id}/submit", new { });

        var late = await DocumentApi.UploadAsync(client, id, "late.pdf", DocumentApi.Pdf());

        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
    }

    [Fact]
    public async Task Download_returns_the_same_bytes_as_an_attachment()
    {
        var (client, id) = await NewDraftAsync();
        var original = DocumentApi.Pdf(3_000);
        original[^1] = 42; // make the content distinguishable
        var upload = await DocumentApi.UploadAsync(client, id, "Penyata Kewangan 2025.pdf", original);
        var document = await upload.Content.ReadFromJsonAsync<DocumentResponse>(Json.Options);

        var response = await client.GetAsync($"{BaseUrl}/{id}/documents/{document!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(original, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Delete_removes_the_document_and_its_file()
    {
        var (client, id) = await NewDraftAsync();
        var upload = await DocumentApi.UploadAsync(client, id, "doc.pdf", DocumentApi.Pdf());
        var document = await upload.Content.ReadFromJsonAsync<DocumentResponse>(Json.Options);
        var filesBefore = StoredFiles().Length;

        var response = await client.DeleteAsync($"{BaseUrl}/{id}/documents/{document!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(filesBefore - 1, StoredFiles().Length);
        var application = await client.GetFromJsonAsync<LoanApplicationResponse>($"{BaseUrl}/{id}", Json.Options);
        Assert.Empty(application!.Documents);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BaseUrl}/{id}/documents/{document.Id}")).StatusCode);
    }

    [Fact]
    public async Task Another_applicant_cannot_upload_download_or_delete()
    {
        var (owner, id) = await NewDraftAsync();
        var upload = await DocumentApi.UploadAsync(owner, id, "doc.pdf", DocumentApi.Pdf());
        var document = await upload.Content.ReadFromJsonAsync<DocumentResponse>(Json.Options);
        var other = await factory.CreateClientAsAsync(UserRole.Applicant);

        // US-03 #6 / A-15: 404 for everything, so nothing is revealed.
        Assert.Equal(HttpStatusCode.NotFound, (await DocumentApi.UploadAsync(other, id, "x.pdf", DocumentApi.Pdf())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{BaseUrl}/{id}/documents/{document!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{BaseUrl}/{id}/documents/{document.Id}")).StatusCode);
    }

    [Theory]
    [InlineData(UserRole.LoanOfficer)]
    [InlineData(UserRole.Approver)]
    public async Task Staff_cannot_use_the_applicant_upload_endpoint(UserRole role)
    {
        var (_, id) = await NewDraftAsync();
        var staff = await factory.CreateClientAsAsync(role);

        var response = await DocumentApi.UploadAsync(staff, id, "x.pdf", DocumentApi.Pdf());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Uploads the real files from docs/uat-files and checks the outcomes promised in
    /// docs/uat-files/README.md, so the UAT document and the code cannot drift apart.
    /// </summary>
    [Theory]
    [InlineData("financial-statement.pdf", HttpStatusCode.Created)]
    [InlineData("ssm-certificate.pdf", HttpStatusCode.Created)]
    [InlineData("exactly-5mb.pdf", HttpStatusCode.Created)]
    [InlineData("too-large.pdf", HttpStatusCode.BadRequest)]
    [InlineData("not-really-a-pdf.pdf", HttpStatusCode.BadRequest)]
    [InlineData("letter.docx", HttpStatusCode.BadRequest)]
    public async Task Uat_test_files_give_the_documented_results(string fileName, HttpStatusCode expected)
    {
        var (client, id) = await NewDraftAsync();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(RepositoryRoot(), "docs", "uat-files", fileName));

        var response = await DocumentApi.UploadAsync(client, id, fileName, bytes);

        Assert.Equal(expected, response.StatusCode);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LoanDesk.slnx")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
