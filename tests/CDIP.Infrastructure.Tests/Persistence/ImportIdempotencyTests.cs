using CDIP.Domain.Entities;
using CDIP.Infrastructure.Persistence.Services;
using CDIP.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CDIP.Infrastructure.Tests.Persistence;

public sealed class ImportIdempotencyTests
    : IClassFixture<PostgreSqlFixture>
{
    private readonly PostgreSqlFixture _fixture;

    public ImportIdempotencyTests(
        PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateWithOutboxAsync_WithSameHash_ShouldCreateOnlyOneImport()
    {
        string hash = new string('b', 64);

        var firstJob = CreateJob(1, hash);
        var secondJob = CreateJob(2, hash);

        await using var firstDb =
            _fixture.CreateDbContext();

        await using var secondDb =
            _fixture.CreateDbContext();

        var firstWriter =
            new ImportJobWriter(firstDb);

        var secondWriter =
            new ImportJobWriter(secondDb);

        // Concurrent upload requests.

        var results = await Task.WhenAll(
            firstWriter.CreateWithOutboxAsync(firstJob),
            secondWriter.CreateWithOutboxAsync(secondJob));

        Assert.Equal(results[0].Id, results[1].Id);

        Assert.Equal(
            results[0].ProcessNumber,
            results[1].ProcessNumber);

        // Sequential duplicate upload.

        await using var thirdDb =
            _fixture.CreateDbContext();

        var thirdWriter =
            new ImportJobWriter(thirdDb);

        var thirdResult =
            await thirdWriter.CreateWithOutboxAsync(
                CreateJob(3, hash));

        Assert.Equal(results[0].Id, thirdResult.Id);

        // Verify persisted database state.

        await using var verificationDb =
            _fixture.CreateDbContext();

        Assert.Equal(
            1,
            await verificationDb.ImportJobs.CountAsync());

        Assert.Equal(
            1,
            await verificationDb.OutboxMessages.CountAsync());
    }

    private static ImportJob CreateJob(
        int number,
        string hash)
    {
        return new ImportJob(
            processNumber: $"IMP-20261202-{number:D6}",
            fileName: $"customers-{number}.csv",
            fileSize: 100,
            fileHash: hash,
            storageKey: $"{Guid.CreateVersion7():N}.csv",
            createdAt: DateTimeOffset.UtcNow);
    }
}