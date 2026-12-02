using System.Text;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using CDIP.Domain.ValueObjects;
using CDIP.Infrastructure.Persistence.Services;
using CDIP.Infrastructure.Tests.Fixtures;
using Xunit;

namespace CDIP.Infrastructure.Tests.Persistence;

public sealed class ImportQueriesTests
    : IClassFixture<PostgreSqlFixture>
{
    private readonly PostgreSqlFixture _fixture;

    public ImportQueriesTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Queries_ShouldReturnHistoryDetailsErrorsAndSummary()
    {
        var now = new DateTimeOffset(
            2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

        var completedJob = CreateJob(1, now);

        completedJob.Start(now.AddSeconds(1));

        completedJob.SetTotalRows(
            3,
            now.AddSeconds(2));

        completedJob.RegisterBatchResult(
            1,
            1,
            1,
            now.AddSeconds(3));

        completedJob.Complete(
            now.AddSeconds(5));

        var pendingJob = CreateJob(
            2,
            now.AddMinutes(1));

        await using (var db = _fixture.CreateDbContext())
        {
            db.ImportJobs.AddRange(
                completedJob,
                pendingJob);

            db.ImportErrors.AddRange(
                new ImportError(
                    importJobId: completedJob.Id,
                    rowNumber: 2,
                    customerId: "=2+2",
                    errorType: ImportErrorType.Validation,
                    originalRowData: "=2+2,invalid-email",
                    details: new[]
                    {
                        new ImportErrorDetail(
                            "INVALID_EMAIL",
                            "Email address is invalid.",
                            "Email")
                    },
                    createdAt: now.AddSeconds(3)),

                new ImportError(
                    importJobId: completedJob.Id,
                    rowNumber: 3,
                    customerId: "TEST-003",
                    errorType: ImportErrorType.Duplicate,
                    originalRowData: "TEST-003,test@example.com",
                    details: new[]
                    {
                        new ImportErrorDetail(
                            "DUPLICATE_EMAIL",
                            "Email already exists.",
                            "Email")
                    },
                    createdAt: now.AddSeconds(3)));

            await db.SaveChangesAsync();
        }

        await using var queryDb =
            _fixture.CreateDbContext();

        var queries = new ImportQueries(
            queryDb,
            TimeProvider.System);

        // History pagination.

        var firstPage = await queries.GetPageAsync(
            1, 1, null);

        Assert.Equal(2L, firstPage.TotalCount);
        Assert.Equal(2L, firstPage.TotalPages);
        Assert.True(firstPage.HasNextPage);

        Assert.Equal(
            pendingJob.Id,
            Assert.Single(firstPage.Items).Id);

        var secondPage = await queries.GetPageAsync(
            2, 1, null);

        Assert.Equal(
            completedJob.Id,
            Assert.Single(secondPage.Items).Id);

        Assert.False(secondPage.HasNextPage);

        // Filter by status.

        var filteredJobs = await queries.GetPageAsync(
            1,
            20,
            ImportJobStatus.PartiallyCompleted);

        Assert.Single(filteredJobs.Items);

        // Import details.

        var detail = await queries.GetByIdAsync(
            completedJob.Id);

        Assert.NotNull(detail);

        Assert.Equal(
            ImportJobStatus.PartiallyCompleted,
            detail.Status);

        Assert.Equal(3, detail.ProcessedRows);
        Assert.Equal(100m, detail.ProgressPercentage);
        Assert.Equal(4d, detail.DurationSeconds);

        // Error pagination.

        var errors = await queries.GetErrorsAsync(
            completedJob.Id,
            1,
            1,
            null);

        Assert.NotNull(errors);
        Assert.Equal(2L, errors.TotalCount);

        Assert.Equal(
            2,
            Assert.Single(errors.Items).RowNumber);

        // Filter errors.

        var duplicates = await queries.GetErrorsAsync(
            completedJob.Id,
            1,
            20,
            ImportErrorType.Duplicate);

        Assert.NotNull(duplicates);

        Assert.Equal(
            3,
            Assert.Single(duplicates.Items).RowNumber);

        // Global summary.

        var summary = await queries.GetSummaryAsync();

        Assert.Equal(2L, summary.TotalImports);
        Assert.Equal(1L, summary.PendingImports);
        Assert.Equal(1L, summary.PartiallyCompletedImports);
        Assert.Equal(3L, summary.ProcessedRows);
        Assert.Equal(1L, summary.SuccessfulRows);
        Assert.Equal(1L, summary.FailedRows);
        Assert.Equal(1L, summary.DuplicateRows);

        // CSV export and formula injection mitigation.

        using var output = new MemoryStream();

        await queries.ExportErrorsAsync(
            completedJob.Id,
            output);

        string csv = Encoding.UTF8.GetString(
            output.ToArray());

        Assert.Contains("Row Number,Customer ID", csv);
        Assert.Contains("INVALID_EMAIL", csv);
        Assert.Contains("DUPLICATE_EMAIL", csv);
        Assert.Contains("\"'=2+2\"", csv);

        // Missing import.

        Assert.Null(await queries.GetByIdAsync(
            Guid.NewGuid()));

        Assert.Null(await queries.GetErrorsAsync(
            Guid.NewGuid(),
            1,
            20,
            null));
    }

    private static ImportJob CreateJob(
        int number,
        DateTimeOffset createdAt)
    {
        return new ImportJob(
            processNumber: $"IMP-20261202-{number:D6}",
            fileName: $"query-test-{number}.csv",
            fileSize: 100,
            fileHash: Convert.ToHexString(
                System.Security.Cryptography
                    .RandomNumberGenerator.GetBytes(32))
                .ToLowerInvariant(),
            storageKey: $"{Guid.CreateVersion7():N}.csv",
            createdAt: createdAt);
    }
}