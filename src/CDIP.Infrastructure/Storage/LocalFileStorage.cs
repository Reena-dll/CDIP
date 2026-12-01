using System.Security.Cryptography;
using CDIP.Application.Abstractions.Storage;

namespace CDIP.Infrastructure.Storage;

public sealed class LocalFileStorage : IFileStorage
{
    private const int BufferSize = 64 * 1024;

    private readonly string _rootPath;
    private readonly long _maxFileSizeBytes;

    public LocalFileStorage(
        string rootPath,
        long maxFileSizeBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maxFileSizeBytes);

        _rootPath = Path.GetFullPath(rootPath);
        _maxFileSizeBytes = maxFileSizeBytes;
    }

    public async Task<StoredFile> SaveAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanRead)
        {
            throw new ArgumentException(
                "Stream must be readable.",
                nameof(content));
        }

        cancellationToken.ThrowIfCancellationRequested();

        Directory.CreateDirectory(_rootPath);

        string storageKey = $"{Guid.CreateVersion7():N}.csv";

        string filePath = GetFilePath(storageKey);

        string temporaryPath = $"{filePath}.tmp";

        long fileSize = 0;

        byte[] buffer = new byte[BufferSize];

        bool temporaryFileCreated = false;

        using var hash =
            IncrementalHash.CreateHash(
                HashAlgorithmName.SHA256);

        try
        {
            await using (var fileStream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous |
                FileOptions.SequentialScan))
            {
                temporaryFileCreated = true;

                int bytesRead;

                while ((bytesRead = await content.ReadAsync(
                    buffer.AsMemory(),
                    cancellationToken)) > 0)
                {
                    if (bytesRead >
                        _maxFileSizeBytes - fileSize)
                    {
                        throw new InvalidDataException(
                            "File size exceeds the allowed limit.");
                    }

                    fileSize += bytesRead;

                    hash.AppendData(buffer, 0, bytesRead);

                    await fileStream.WriteAsync(
                        buffer.AsMemory(0, bytesRead),
                        cancellationToken);
                }

                if (fileSize == 0)
                {
                    throw new InvalidDataException(
                        "Uploaded file cannot be empty.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                fileStream.Flush(flushToDisk: true);
            }

            string fileHash = Convert.ToHexStringLower(
                hash.GetHashAndReset());

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(temporaryPath, filePath);

            return new StoredFile(
                StorageKey: storageKey,
                FileSize: fileSize,
                FileHash: fileHash);
        }
        catch
        {
            if (temporaryFileCreated)
            {
                TryDeleteTemporaryFile(temporaryPath);
            }

            throw;
        }
    }

    public Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string filePath = GetFilePath(storageKey);

        Stream stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan);

        return Task.FromResult(stream);
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string filePath = GetFilePath(storageKey);

        File.Delete(filePath);

        return Task.CompletedTask;
    }

    private string GetFilePath(string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            storageKey);

        if (storageKey.Length != 36 ||
            !storageKey.EndsWith(
                ".csv",
                StringComparison.Ordinal) ||
            !Guid.TryParseExact(
                storageKey[..32],
                "N",
                out _))
        {
            throw new ArgumentException(
                "Invalid storage key.",
                nameof(storageKey));
        }

        return Path.Combine(_rootPath, storageKey);
    }

    private static void TryDeleteTemporaryFile(
        string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (IOException)
        {
            // Preserve the original exception.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original exception.
        }
    }
}