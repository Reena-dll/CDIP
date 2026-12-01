using System.Security.Cryptography;
using System.Text;
using CDIP.Infrastructure.Storage;
using Xunit;

namespace CDIP.Infrastructure.Tests.Storage;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _rootPath = Path.Combine(
        Path.GetTempPath(),
        "cdip-storage-tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task SaveAsync_WithValidContent_ShouldStoreFile()
    {
        var storage = new LocalFileStorage(
            _rootPath,
            1024);

        byte[] content = Encoding.UTF8.GetBytes(
            "Customer ID,First Name\nCUS-001,Test");

        using var stream = new MemoryStream(content);

        var result = await storage.SaveAsync(stream);

        string expectedHash = Convert.ToHexStringLower(
            SHA256.HashData(content));

        Assert.Equal((long)content.Length, result.FileSize);
        Assert.Equal(expectedHash, result.FileHash);
        Assert.EndsWith(".csv", result.StorageKey);

        string filePath = Path.Combine(
            _rootPath,
            result.StorageKey);

        Assert.True(File.Exists(filePath));
        Assert.Single(Directory.GetFiles(_rootPath));

        await using (var savedStream =
            await storage.OpenReadAsync(result.StorageKey))
        {
            using var output = new MemoryStream();

            await savedStream.CopyToAsync(output);

            Assert.Equal(content, output.ToArray());
        }

        await storage.DeleteAsync(result.StorageKey);

        Assert.False(File.Exists(filePath));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1025)]
    public async Task SaveAsync_WithInvalidSize_ShouldFail(
        int size)
    {
        var storage = new LocalFileStorage(
            _rootPath,
            1024);

        using var stream = new MemoryStream(
            new byte[size]);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => storage.SaveAsync(stream));

        Assert.Empty(Directory.GetFiles(_rootPath));
    }

    [Theory]
    [InlineData("../customers.csv")]
    [InlineData("invalid-storage-key.csv")]
    public async Task OpenReadAsync_WithInvalidKey_ShouldFail(
        string storageKey)
    {
        var storage = new LocalFileStorage(
            _rootPath,
            1024);

        await Assert.ThrowsAsync<ArgumentException>(
            () => storage.OpenReadAsync(storageKey));
    }

    [Fact]
    public async Task SaveAsync_WhenCancelled_ShouldFail()
    {
        var storage = new LocalFileStorage(
            _rootPath,
            1024);

        using var stream = new MemoryStream(new byte[100]);

        using var cancellation = new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.SaveAsync(
                stream,
                cancellation.Token));

        Assert.False(Directory.Exists(_rootPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
        {
            Directory.Delete(
                _rootPath,
                recursive: true);
        }
    }
}