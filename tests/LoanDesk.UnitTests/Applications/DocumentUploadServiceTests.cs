using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.UnitTests.Domain;

namespace LoanDesk.UnitTests.Applications;

/// <summary>
/// The upload order (validate -> write file -> save row -> compensate on failure),
/// tested with hand-written fakes instead of a database and a disk.
/// </summary>
public class DocumentUploadServiceTests
{
    private sealed class FakeRepository(LoanApplication application, bool failOnSave) : ILoanApplicationRepository
    {
        public Task<LoanApplication?> GetAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<LoanApplication?>(id == application.Id ? application : null);
        public Task<IReadOnlyList<LoanApplicationSummary>> ListForApplicantAsync(string applicantId, CancellationToken ct) =>
            throw new NotSupportedException();
        public void Add(LoanApplication a) => throw new NotSupportedException();
        public Task SaveChangesAsync(CancellationToken ct) =>
            failOnSave ? throw new InvalidOperationException("Database unavailable") : Task.CompletedTask;
    }

    private sealed class FakeStorage : IDocumentStorage
    {
        public List<string> Saved { get; } = [];
        public List<string> Deleted { get; } = [];
        public Task SaveAsync(string name, Stream content, CancellationToken ct) { Saved.Add(name); return Task.CompletedTask; }
        public Task<Stream> OpenReadAsync(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(string name, CancellationToken ct) { Deleted.Add(name); return Task.CompletedTask; }
    }

    private static (ApplicantApplicationService Service, FakeStorage Storage, LoanApplication Application) Create(bool failOnSave)
    {
        var application = LoanApplication.CreateDraft(TestData.Applicant, LoanApplicationDetails.Empty, TestData.Now);
        var storage = new FakeStorage();
        var service = new ApplicantApplicationService(
            new FakeRepository(application, failOnSave), TestData.Eligible, storage, TimeProvider.System);
        return (service, storage, application);
    }

    private static MemoryStream Pdf() => new("%PDF-1.4 test"u8.ToArray());

    [Fact]
    public async Task File_is_deleted_again_when_the_database_save_fails()
    {
        var (service, storage, application) = Create(failOnSave: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UploadDocumentAsync(TestData.Applicant, application.Id, "a.pdf", 13, Pdf(), CancellationToken.None));

        var saved = Assert.Single(storage.Saved);
        Assert.Equal([saved], storage.Deleted); // compensated: no orphaned file left behind
    }

    [Fact]
    public async Task Successful_upload_keeps_the_file()
    {
        var (service, storage, application) = Create(failOnSave: false);

        await service.UploadDocumentAsync(TestData.Applicant, application.Id, "a.pdf", 13, Pdf(), CancellationToken.None);

        Assert.Single(storage.Saved);
        Assert.Empty(storage.Deleted);
    }

    [Fact]
    public async Task Invalid_file_is_rejected_before_anything_is_written()
    {
        var (service, storage, application) = Create(failOnSave: false);
        var notPdf = new MemoryStream("PK\u0003\u0004"u8.ToArray());

        await Assert.ThrowsAsync<RequestValidationException>(() =>
            service.UploadDocumentAsync(TestData.Applicant, application.Id, "a.pdf", 4, notPdf, CancellationToken.None));

        Assert.Empty(storage.Saved);
        Assert.Empty(application.Documents);
    }
}
