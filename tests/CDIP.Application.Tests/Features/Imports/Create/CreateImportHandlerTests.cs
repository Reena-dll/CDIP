using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Abstractions.Storage;
using CDIP.Application.Features.Imports.Create;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CDIP.Application.Tests.Features.Imports.Create;

public sealed class CreateImportHandlerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private const string ProcessNumber =
        "IMP-20261201-000001";

    private readonly IFileStorage _fileStorage =
        Substitute.For<IFileStorage>();

    private readonly IProcessNumberGenerator _generator =
        Substitute.For<IProcessNumberGenerator>();

    private readonly IImportJobWriter _writer =
        Substitute.For<IImportJobWriter>();

    private readonly StoredFile _storedFile = new(
        StorageKey: "test.csv",
        FileSize: 100,
        FileHash: new string('a', 64));

    private readonly CreateImportHandler _handler;

    public CreateImportHandlerTests()
    {
        _fileStorage.SaveAsync(
                Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_storedFile));

        _generator.GenerateAsync(
                Now,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ProcessNumber));

        _writer.CreateWithOutboxAsync(
        Arg.Any<ImportJob>(),
        Arg.Any<CancellationToken>())
        .Returns(call => Task.FromResult(
        call.Arg<ImportJob>()));

        _handler = new CreateImportHandler(
            _fileStorage,
            _generator,
            _writer,
            new FixedTimeProvider());
    }

    [Fact]
    public async Task HandleAsync_WithValidFile_ShouldCreateImport()
    {
        using var stream = new MemoryStream(new byte[100]);

        var command = new CreateImportCommand(
            "customers.csv",
            stream);

        var result = await _handler.HandleAsync(command);

        Assert.NotEqual(Guid.Empty, result.ImportJobId);
        Assert.False(result.IsDuplicateUpload);
        Assert.Equal(ProcessNumber, result.ProcessNumber);
        Assert.Equal(ImportJobStatus.Pending, result.Status);
        Assert.Equal(Now, result.CreatedAt);

        await _fileStorage.Received(1)
            .SaveAsync(
                stream,
                Arg.Any<CancellationToken>());

        await _generator.Received(1)
            .GenerateAsync(
                Now,
                Arg.Any<CancellationToken>());

        await _writer.Received(1)
            .CreateWithOutboxAsync(
                Arg.Is<ImportJob>(job =>
                    job.Id == result.ImportJobId &&
                    job.FileName == "customers.csv" &&
                    job.FileSize == _storedFile.FileSize &&
                    job.FileHash == _storedFile.FileHash &&
                    job.StorageKey == _storedFile.StorageKey &&
                    job.ProcessNumber == ProcessNumber &&
                    job.Status == ImportJobStatus.Pending),
                Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("customers.xlsx")]
    [InlineData("../customers.csv")]
    public async Task HandleAsync_WithInvalidFileName_ShouldFail(
        string fileName)
    {
        using var stream = new MemoryStream(new byte[100]);

        var command = new CreateImportCommand(
            fileName,
            stream);

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => _handler.HandleAsync(command));

        await _fileStorage.DidNotReceive()
            .SaveAsync(
                Arg.Any<Stream>(),
                Arg.Any<CancellationToken>());

        await _writer.DidNotReceive()
            .CreateWithOutboxAsync(
                Arg.Any<ImportJob>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenStorageFails_ShouldNotCreateJob()
    {
        using var stream = new MemoryStream(new byte[100]);

        _fileStorage.SaveAsync(
                Arg.Any<Stream>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StoredFile>(
                new IOException("Storage failure.")));

        var command = new CreateImportCommand(
            "customers.csv",
            stream);

        await Assert.ThrowsAsync<IOException>(
            () => _handler.HandleAsync(command));

        await _generator.DidNotReceive()
            .GenerateAsync(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>());

        await _writer.DidNotReceive()
            .CreateWithOutboxAsync(
                Arg.Any<ImportJob>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPersistenceFails_ShouldThrow()
    {
        using var stream = new MemoryStream(new byte[100]);

        _writer.CreateWithOutboxAsync(
                Arg.Any<ImportJob>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ImportJob>(
                new InvalidOperationException("Persistence failure.")));

        var command = new CreateImportCommand(
            "customers.csv",
            stream);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(command));
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}