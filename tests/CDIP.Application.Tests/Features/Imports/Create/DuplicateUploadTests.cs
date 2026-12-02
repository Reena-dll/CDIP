using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Abstractions.Storage;
using CDIP.Application.Features.Imports.Create;
using CDIP.Domain.Entities;
using NSubstitute;
using Xunit;

namespace CDIP.Application.Tests.Features.Imports.Create;

public sealed class DuplicateUploadTests
{
    [Fact]
    public async Task HandleAsync_WithDuplicateUpload_ShouldReturnExistingJob()
    {
        var storage = Substitute.For<IFileStorage>();

        var generator =
            Substitute.For<IProcessNumberGenerator>();

        var writer =
            Substitute.For<IImportJobWriter>();

        string hash = new string('a', 64);

        var existingJob = new ImportJob(
            processNumber: "IMP-20261202-000001",
            fileName: "original.csv",
            fileSize: 100,
            fileHash: hash,
            storageKey: "original.csv",
            createdAt: DateTimeOffset.UtcNow);

        storage.SaveAsync(
                Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                new StoredFile(
                    "duplicate.csv",
                    100,
                    hash)));

        generator.GenerateAsync(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                "IMP-20261202-000002"));

        writer.CreateWithOutboxAsync(
                Arg.Any<ImportJob>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(existingJob));

        var handler = new CreateImportHandler(
            storage,
            generator,
            writer,
            TimeProvider.System);

        using var stream = new MemoryStream(
            new byte[] { 1, 2, 3 });

        var result = await handler.HandleAsync(
            new CreateImportCommand(
                "duplicate.csv",
                stream));

        Assert.True(result.IsDuplicateUpload);

        Assert.Equal(
            existingJob.Id,
            result.ImportJobId);

        Assert.Equal(
            existingJob.ProcessNumber,
            result.ProcessNumber);

        await storage.Received(1).DeleteAsync(
            "duplicate.csv",
            Arg.Any<CancellationToken>());

        await storage.DidNotReceive().DeleteAsync(
            "original.csv",
            Arg.Any<CancellationToken>());
    }
}