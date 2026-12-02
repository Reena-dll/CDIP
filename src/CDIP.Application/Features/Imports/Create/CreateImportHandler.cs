using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Abstractions.Storage;
using CDIP.Domain.Entities;

namespace CDIP.Application.Features.Imports.Create;

public sealed class CreateImportHandler
{
    private readonly IFileStorage _fileStorage;
    private readonly IProcessNumberGenerator _processNumberGenerator;
    private readonly IImportJobWriter _importJobWriter;
    private readonly TimeProvider _timeProvider;

    public CreateImportHandler(
        IFileStorage fileStorage,
        IProcessNumberGenerator processNumberGenerator,
        IImportJobWriter importJobWriter,
        TimeProvider timeProvider)
    {
        _fileStorage = fileStorage;
        _processNumberGenerator = processNumberGenerator;
        _importJobWriter = importJobWriter;
        _timeProvider = timeProvider;
    }

    public async Task<CreateImportResult> HandleAsync(
        CreateImportCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        cancellationToken.ThrowIfCancellationRequested();

        // 1. Validate upload request

        string fileName = ValidateFileName(command.FileName);

        ArgumentNullException.ThrowIfNull(command.Content);

        if (!command.Content.CanRead)
        {
            throw new ArgumentException(
                "File content must be readable.",
                nameof(command.Content));
        }

        // 2. Store file and calculate SHA-256 hash

        var storedFile = await _fileStorage.SaveAsync(
            command.Content,
            cancellationToken);

        // 3. Generate import process number

        var createdAt = _timeProvider.GetUtcNow();

        string processNumber =
            await _processNumberGenerator.GenerateAsync(
                createdAt,
                cancellationToken);

        // 4. Create domain entity

        var importJob = new ImportJob(
            processNumber: processNumber,
            fileName: fileName,
            fileSize: storedFile.FileSize,
            fileHash: storedFile.FileHash,
            storageKey: storedFile.StorageKey,
            createdAt: createdAt);

        // 5. Persist import job and outbox message atomically

        var savedJob = await _importJobWriter.CreateWithOutboxAsync(
            importJob,
            cancellationToken);

        bool isDuplicateUpload = savedJob.Id != importJob.Id;

        if (isDuplicateUpload &&
            savedJob.StorageKey != importJob.StorageKey)
        {
            try
            {
                await _fileStorage.DeleteAsync(
                    importJob.StorageKey,
                    CancellationToken.None);
            }
            catch (IOException)
            {
                // Orphan file cleanup will handle this later.
            }
            catch (UnauthorizedAccessException)
            {
                // Orphan file cleanup will handle this later.
            }
        }

        return new CreateImportResult(
            ImportJobId: savedJob.Id,
            ProcessNumber: savedJob.ProcessNumber,
            Status: savedJob.Status,
            CreatedAt: savedJob.CreatedAt,
            IsDuplicateUpload: isDuplicateUpload);
    }

    private static string ValidateFileName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        fileName = fileName.Trim();

        if (fileName.Length > 255)
        {
            throw new ArgumentException(
                "File name cannot exceed 255 characters.",
                nameof(fileName));
        }

        if (fileName.Contains('/') ||
            fileName.Contains('\\') ||
            fileName.Contains('\0'))
        {
            throw new ArgumentException(
                "File name must not contain path information.",
                nameof(fileName));
        }

        if (!string.Equals(
            Path.GetExtension(fileName),
            ".csv",
            StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Only CSV files are supported.",
                nameof(fileName));
        }

        return fileName;
    }
}