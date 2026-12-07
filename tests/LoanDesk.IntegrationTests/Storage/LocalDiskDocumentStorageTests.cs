using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Storage;

public sealed class LocalDiskDocumentStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "loandesk-storage-tests", Guid.NewGuid().ToString("N"));
    private readonly IDocumentStorage _storage;

    public LocalDiskDocumentStorageTests()
    {
        // Resolved through the real registration, as the API does.
        _storage = new ServiceCollection()
            .AddInfrastructure("Server=unused", _root)
            .BuildServiceProvider()
            .GetRequiredService<IDocumentStorage>();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static string NewName() => $"{Guid.NewGuid():N}.pdf";

    [Fact]
    public async Task Saved_file_can_be_read_back_and_deleted()
    {
        var name = NewName();
        await _storage.SaveAsync(name, new MemoryStream([1, 2, 3]), CancellationToken.None);

        await using (var read = await _storage.OpenReadAsync(name, CancellationToken.None))
        {
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.Equal([1, 2, 3], copy.ToArray());
        }

        await _storage.DeleteAsync(name, CancellationToken.None);
        await Assert.ThrowsAsync<NotFoundException>(() => _storage.OpenReadAsync(name, CancellationToken.None));
    }

    [Fact]
    public async Task Existing_file_is_never_overwritten()
    {
        var name = NewName();
        await _storage.SaveAsync(name, new MemoryStream([1]), CancellationToken.None);

        await Assert.ThrowsAsync<IOException>(() => _storage.SaveAsync(name, new MemoryStream([2]), CancellationToken.None));
    }

    [Theory]
    [InlineData("../../appsettings.json")]
    [InlineData("..\\..\\appsettings.json")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("statement.pdf")]
    [InlineData("0123456789abcdef0123456789abcdef.pdf\n")]
    public async Task Names_that_are_not_generated_names_are_refused(string name)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.OpenReadAsync(name, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.DeleteAsync(name, CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_a_missing_file_is_not_an_error()
    {
        await _storage.SaveAsync(NewName(), new MemoryStream([1]), CancellationToken.None); // folder exists

        await _storage.DeleteAsync(NewName(), CancellationToken.None);
    }

    [Fact]
    public async Task Deleting_when_the_storage_folder_does_not_exist_is_not_an_error()
    {
        // Regression test for BUG-002 (DirectoryNotFoundException on a fresh server).
        Assert.False(Directory.Exists(_root));

        await _storage.DeleteAsync(NewName(), CancellationToken.None);
    }
}
