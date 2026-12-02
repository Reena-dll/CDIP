using CDIP.Application.Features.Imports.Process;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using CDIP.Infrastructure.Persistence;
using CDIP.Infrastructure.Persistence.Services;
using CDIP.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using System.Text;
using CDIP.Infrastructure.Csv;
using CDIP.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace CDIP.Infrastructure.Tests.Persistence;

public sealed class ImportBatchWriterTests
    : IClassFixture<PostgreSqlFixture>
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;
    private readonly ImportBatchWriter _writer;

    private readonly Guid _leaseToken =
    Guid.CreateVersion7();

    public ImportBatchWriterTests(
        PostgreSqlFixture fixture)
    {
        _fixture = fixture;

        _writer = new ImportBatchWriter(
            new TestDbContextFactory(fixture),
            new TestClock());
    }

    [Fact]
    public async Task WriteAsync_ShouldPersistAndDeduplicateBatches()
    {
        var job = await CreateJobAsync(900001, 8);

        var firstBatch = new[]
        {
            // Valid
            CreateRow(1, "BATCH-A",
                "10000000146", "a@example.com"),

            // Duplicate Customer ID
            CreateRow(2, "BATCH-A",
                "19090909018", "b@example.com"),

            // Valid: previous rejected row does not reserve keys
            CreateRow(3, "BATCH-B",
                "19090909018", "b@example.com"),

            // Duplicate National ID
            CreateRow(4, "BATCH-C",
                "10000000146", "c@example.com"),

            // Duplicate Email
            CreateRow(5, "BATCH-D",
                "10000000214", "a@example.com"),

            // Validation error
            CreateRow(6, "BATCH-E",
                "10000000214", "invalid-email")
        };

        var firstResult = await _writer.WriteAsync(
            job.Id,
             _leaseToken,
            1,
            firstBatch);

        Assert.Equal(2, firstResult.SuccessfulRows);
        Assert.Equal(1, firstResult.FailedRows);
        Assert.Equal(3, firstResult.DuplicateRows);
        Assert.Equal(6, firstResult.ProcessedRows);
        Assert.False(firstResult.AlreadyCommitted);

        // Replay the same batch.

        var replayResult = await _writer.WriteAsync(
            job.Id,
             _leaseToken,
            1,
            firstBatch);

        Assert.True(replayResult.AlreadyCommitted);

        Assert.Equal(
            firstResult.SuccessfulRows,
            replayResult.SuccessfulRows);

        // Process next batch.

        var secondBatch = new[]
        {
            CreateRow(7, "BATCH-F",
                "10000000214", "f@example.com"),

            CreateRow(8, "BATCH-A",
                "19090909018", "b@example.com")
        };

        var secondResult = await _writer.WriteAsync(
            job.Id,
             _leaseToken,
            2,
            secondBatch);

        Assert.Equal(1, secondResult.SuccessfulRows);
        Assert.Equal(0, secondResult.FailedRows);
        Assert.Equal(1, secondResult.DuplicateRows);

        // Verify persisted database state.

        await using var db = _fixture.CreateDbContext();

        var customers = await db.Customers
            .Where(x => x.CustomerId.StartsWith("BATCH-"))
            .OrderBy(x => x.CustomerId)
            .ToListAsync();

        Assert.Equal(3, customers.Count);

        Assert.Equal(
            new[] { "BATCH-A", "BATCH-B", "BATCH-F" },
            customers.Select(x => x.CustomerId).ToArray());

        var errors = await db.ImportErrors
            .Where(x => x.ImportJobId == job.Id)
            .OrderBy(x => x.RowNumber)
            .ToListAsync();

        Assert.Equal(5, errors.Count);

        Assert.Equal(
            new[] { 2, 4, 5, 6, 8 },
            errors.Select(x => x.RowNumber).ToArray());

        Assert.Equal(
            "DUPLICATE_CUSTOMER_ID",
            Assert.Single(errors[0].Details).ErrorCode);

        Assert.Equal(
            "DUPLICATE_NATIONAL_ID",
            Assert.Single(errors[1].Details).ErrorCode);

        Assert.Equal(
            "DUPLICATE_EMAIL",
            Assert.Single(errors[2].Details).ErrorCode);

        Assert.Equal(
            ImportErrorType.Validation,
            errors[3].ErrorType);

        Assert.Equal(
            ImportErrorType.Duplicate,
            errors[4].ErrorType);

        Assert.Equal(3, errors[4].Details.Count);

        var savedJob = await db.ImportJobs
            .SingleAsync(x => x.Id == job.Id);

        Assert.Equal(8, savedJob.ProcessedRows);
        Assert.Equal(3, savedJob.SuccessfulRows);
        Assert.Equal(1, savedJob.FailedRows);
        Assert.Equal(4, savedJob.DuplicateRows);

        var batches = await db.ImportBatches
            .Where(x => x.ImportJobId == job.Id)
            .OrderBy(x => x.BatchNumber)
            .ToListAsync();

        Assert.Equal(2, batches.Count);

        Assert.Equal(1, batches[0].StartRowNumber);
        Assert.Equal(6, batches[0].EndRowNumber);

        Assert.Equal(7, batches[1].StartRowNumber);
        Assert.Equal(8, batches[1].EndRowNumber);

        Assert.Equal(
            ImportJobStatus.Processing,
            savedJob.Status);
    }

    [Fact]
    public async Task WriteAsync_WhenErrorCopyFails_ShouldRollback()
    {
        var job = await CreateJobAsync(900002, 2);

        var validRow = CreateRow(
            1,
            "ROLLBACK-A",
            "10000000382",
            "rollback@example.com");

        var invalidRow = CreateRow(
            2,
            "ROLLBACK-B",
            "10000000382",
            "invalid-email");

        // Deliberately create a conflicting error record
        // to force a database failure during error COPY.

        await using (var db = _fixture.CreateDbContext())
        {
            db.ImportErrors.Add(new ImportError(
                importJobId: job.Id,
                rowNumber: invalidRow.Row.RowNumber,
                customerId: invalidRow.Row.CustomerId,
                errorType: ImportErrorType.Validation,
                originalRowData:
                    invalidRow.Row.OriginalRowData,
                details: invalidRow.Validation.Errors,
                createdAt: Now));

            await db.SaveChangesAsync();
        }

        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => _writer.WriteAsync(
                    job.Id,
                     _leaseToken,
                    1,
                    new[] { validRow, invalidRow }));

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            exception.SqlState);

        await using var verificationDb =
            _fixture.CreateDbContext();

        Assert.False(
            await verificationDb.Customers.AnyAsync(
                x => x.CustomerId == "ROLLBACK-A"));

        Assert.False(
            await verificationDb.ImportBatches.AnyAsync(
                x => x.ImportJobId == job.Id));

        var savedJob = await verificationDb.ImportJobs
            .SingleAsync(x => x.Id == job.Id);

        Assert.Equal(0, savedJob.ProcessedRows);
        Assert.Equal(0, savedJob.SuccessfulRows);
        Assert.Equal(0, savedJob.FailedRows);
        Assert.Equal(0, savedJob.DuplicateRows);

        Assert.Equal(
            1,
            await verificationDb.ImportErrors.CountAsync(
                x => x.ImportJobId == job.Id));
    }

    private async Task<ImportJob> CreateJobAsync(
        int number,
        int totalRows)
    {
        var job = new ImportJob(
            processNumber: $"IMP-20261201-{number:D6}",
            fileName: "batch-test.csv",
            fileSize: 1000,
            fileHash: Convert.ToHexString(
            System.Security.Cryptography.RandomNumberGenerator
                .GetBytes(32))
            .ToLowerInvariant(),
            storageKey: $"{Guid.CreateVersion7():N}.csv",
            createdAt: Now);

        job.Start(Now.AddSeconds(1));

        job.SetTotalRows(
            totalRows,
            Now.AddSeconds(2));

        await using var db = _fixture.CreateDbContext();

        db.ImportJobs.Add(job);

        db.Entry(job)
            .Property<Guid?>("LeaseToken")
            .CurrentValue = _leaseToken;

        db.Entry(job)
            .Property<DateTimeOffset?>("LeaseExpiresAt")
            .CurrentValue = DateTimeOffset.UtcNow.AddMinutes(10);

        await db.SaveChangesAsync();

        return job;
    }

    [Fact]
    public async Task Handler_ShouldRecoverAndCompleteImport()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        try
        {
            var storage = new LocalFileStorage(
                root,
                1024 * 1024);

            const string csv =
                """
            Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date
            REC-A,Test,Customer,10000000450,recovery-a@example.com,,,2020-01-01
            REC-B,Test,Customer,10000000528,recovery-b@example.com,,,2020-01-01
            REC-C,Test,Customer,10000000696,recovery-a@example.com,,,2020-01-01
            REC-D,Test,Customer,10000000764,invalid-email,,,2020-01-01
            """;

            using var content = new MemoryStream(
                Encoding.UTF8.GetBytes(csv));

            var storedFile = await storage.SaveAsync(content);

            var job = new ImportJob(
                processNumber: "IMP-20261201-900003",
                fileName: "recovery.csv",
                fileSize: storedFile.FileSize,
                fileHash: storedFile.FileHash,
                storageKey: storedFile.StorageKey,
                createdAt: Now);

            await using (var db = _fixture.CreateDbContext())
            {
                db.ImportJobs.Add(job);
                await db.SaveChangesAsync();
            }

            var store = new ImportJobProcessingStore(
                new TestDbContextFactory(_fixture),
                NullLogger<ImportJobProcessingStore>.Instance);

            // Worker A acquires the import.

            var firstState =
                (await store.AcquireAsync(job.Id))!;

            await Assert.ThrowsAsync<ImportLeaseException>(
                () => store.AcquireAsync(job.Id));

            await store.SetTotalRowsAsync(
                job.Id,
                firstState.LeaseToken,
                4);

            // Worker A commits the first batch.

            await _writer.WriteAsync(
                job.Id,
                firstState.LeaseToken,
                1,
                new[]
                {
                CreateRow(
                    1,
                    "REC-A",
                    "10000000450",
                    "recovery-a@example.com")
                });

            // Simulate an abandoned, expired lease.

            await using (var db = _fixture.CreateDbContext())
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                UPDATE public.import_jobs
                SET lease_expires_at =
                    clock_timestamp() - interval '1 second'
                WHERE id = {job.Id}
                """);
            }

            // Worker B acquires ownership.

            var secondState =
                (await store.AcquireAsync(job.Id))!;

            Assert.NotEqual(
                firstState.LeaseToken,
                secondState.LeaseToken);

            Assert.Equal(1, secondState.ProcessedRows);
            Assert.Equal(2, secondState.NextBatchNumber);

            // Old worker cannot persist data anymore.

            await Assert.ThrowsAsync<ImportLeaseException>(
                () => _writer.WriteAsync(
                    job.Id,
                    firstState.LeaseToken,
                    2,
                    new[]
                    {
                    CreateRow(
                        2,
                        "REC-B",
                        "10000000528",
                        "recovery-b@example.com")
                    }));

            // Old worker cannot release the new lease.

            await store.ReleaseAsync(
                job.Id,
                firstState.LeaseToken);

            await Assert.ThrowsAsync<ImportLeaseException>(
                () => store.AcquireAsync(job.Id));

            await store.ReleaseAsync(
                job.Id,
                secondState.LeaseToken);

            // Resume processing using the real handler.

            var handler = new ImportProcessingHandler(
                store,
                storage,
                new CsvCustomerReader(),
                new CustomerRowValidator(),
                _writer);

            await handler.HandleAsync(job.Id);

            // Simulate redelivery after successful completion.

            await handler.HandleAsync(job.Id);

            await using var verificationDb =
                _fixture.CreateDbContext();

            var savedJob = await verificationDb.ImportJobs
                .SingleAsync(x => x.Id == job.Id);

            Assert.Equal(
                ImportJobStatus.PartiallyCompleted,
                savedJob.Status);

            Assert.Equal(4, savedJob.TotalRows);
            Assert.Equal(4, savedJob.ProcessedRows);
            Assert.Equal(2, savedJob.SuccessfulRows);
            Assert.Equal(1, savedJob.FailedRows);
            Assert.Equal(1, savedJob.DuplicateRows);

            Assert.Equal(
                2,
                await verificationDb.Customers.CountAsync(
                    x => x.CustomerId.StartsWith("REC-")));

            Assert.Equal(
                2,
                await verificationDb.ImportErrors.CountAsync(
                    x => x.ImportJobId == job.Id));

            Assert.Equal(
                2,
                await verificationDb.ImportBatches.CountAsync(
                    x => x.ImportJobId == job.Id));

            Assert.Null(
                verificationDb.Entry(savedJob)
                    .Property<Guid?>("LeaseToken")
                    .CurrentValue);

            Assert.Null(
                verificationDb.Entry(savedJob)
                    .Property<DateTimeOffset?>("LeaseExpiresAt")
                    .CurrentValue);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Handler_WithInvalidHeader_ShouldFailImport()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        try
        {
            var storage = new LocalFileStorage(
                root,
                1024 * 1024);

            const string csv =
                """
            Customer ID,First Name
            INVALID-HEADER-A,Test
            """;

            using var content = new MemoryStream(
                Encoding.UTF8.GetBytes(csv));

            var storedFile = await storage.SaveAsync(content);

            var job = new ImportJob(
                processNumber: "IMP-20261201-900004",
                fileName: "invalid-header.csv",
                fileSize: storedFile.FileSize,
                fileHash: storedFile.FileHash,
                storageKey: storedFile.StorageKey,
                createdAt: Now);

            await using (var db = _fixture.CreateDbContext())
            {
                db.ImportJobs.Add(job);
                await db.SaveChangesAsync();
            }

            var store = new ImportJobProcessingStore(
                new TestDbContextFactory(_fixture),
                NullLogger<ImportJobProcessingStore>.Instance);

            var handler = new ImportProcessingHandler(
                store,
                storage,
                new CsvCustomerReader(),
                new CustomerRowValidator(),
                _writer);

            await handler.HandleAsync(job.Id);

            await using var verificationDb =
                _fixture.CreateDbContext();

            var savedJob = await verificationDb.ImportJobs
                .SingleAsync(x => x.Id == job.Id);

            Assert.Equal(
                ImportJobStatus.Failed,
                savedJob.Status);

            Assert.NotNull(savedJob.FailureReason);
            Assert.Equal(0, savedJob.ProcessedRows);

            Assert.False(
                await verificationDb.ImportBatches.AnyAsync(
                    x => x.ImportJobId == job.Id));

            Assert.False(
                await verificationDb.Customers.AnyAsync(
                    x => x.CustomerId == "INVALID-HEADER-A"));

            Assert.Null(
                verificationDb.Entry(savedJob)
                    .Property<Guid?>("LeaseToken")
                    .CurrentValue);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RegisterFailureAsync_ShouldFailAfterFiveAttempts()
    {
        var job = await CreateJobAsync(900005, 10);

        var store = new ImportJobProcessingStore(
            new TestDbContextFactory(_fixture),
            NullLogger<ImportJobProcessingStore>.Instance);

        Guid leaseToken = _leaseToken;

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            bool exhausted = await store.RegisterFailureAsync(
                job.Id,
                leaseToken,
                "SimulatedFailure");

            Assert.Equal(attempt == 5, exhausted);

            if (!exhausted)
            {
                await store.ReleaseAsync(job.Id, leaseToken);

                var state = await store.AcquireAsync(job.Id);

                Assert.NotNull(state);

                leaseToken = state!.LeaseToken;
            }
        }

        await using var db = _fixture.CreateDbContext();

        var savedJob = await db.ImportJobs
            .SingleAsync(x => x.Id == job.Id);

        Assert.Equal(ImportJobStatus.Failed, savedJob.Status);

        Assert.Equal(
            5,
            db.Entry(savedJob)
                .Property<int>("RetryCount")
                .CurrentValue);

        Assert.Equal(
            "SimulatedFailure",
            db.Entry(savedJob)
                .Property<string?>("LastProcessingError")
                .CurrentValue);

        Assert.Null(
            db.Entry(savedJob)
                .Property<Guid?>("LeaseToken")
                .CurrentValue);

        Assert.NotNull(savedJob.FailureReason);

        // Terminal jobs cannot be processed again.
        Assert.Null(await store.AcquireAsync(job.Id));
    }
    [Fact]
    public async Task WriteAsync_WithConcurrentImports_ShouldPreventDuplicates()
    {
        var firstJob = await CreateJobAsync(900006, 1);
        var secondJob = await CreateJobAsync(900007, 1);

        var firstRow = CreateRow(
            1,
            "PARALLEL-001",
            "10000000832",
            "parallel@example.com");

        var secondRow = CreateRow(
            1,
            "PARALLEL-001",
            "10000000832",
            "parallel@example.com");

        var results = await Task.WhenAll(
            _writer.WriteAsync(
                firstJob.Id,
                _leaseToken,
                1,
                new[] { firstRow }),

            _writer.WriteAsync(
                secondJob.Id,
                _leaseToken,
                1,
                new[] { secondRow }));

        Assert.Equal(
            1,
            results.Sum(x => x.SuccessfulRows));

        Assert.Equal(
            1,
            results.Sum(x => x.DuplicateRows));

        Assert.Equal(
            0,
            results.Sum(x => x.FailedRows));

        await using var db = _fixture.CreateDbContext();

        Assert.Equal(
            1,
            await db.Customers.CountAsync(
                x => x.CustomerId == "PARALLEL-001"));

        Assert.Equal(
            2,
            await db.ImportBatches.CountAsync(
                x => x.ImportJobId == firstJob.Id ||
                     x.ImportJobId == secondJob.Id));

        var error = await db.ImportErrors
            .SingleAsync(
                x => x.ImportJobId == firstJob.Id ||
                     x.ImportJobId == secondJob.Id);

        Assert.Equal(
            ImportErrorType.Duplicate,
            error.ErrorType);

        Assert.Equal(3, error.Details.Count);
    }

    private static ImportBatchRow CreateRow(
        int rowNumber,
        string customerId,
        string nationalId,
        string email)
    {
        var row = new CsvCustomerRow(
            RowNumber: rowNumber,
            OriginalRowData:
                $"{customerId},Test,Customer," +
                $"{nationalId},{email},,,2020-01-01",
            CustomerId: customerId,
            FirstName: "Test",
            LastName: "Customer",
            NationalId: nationalId,
            Email: email,
            Phone: null,
            BirthDate: null,
            CreatedDate: "2020-01-01");

        var validator = new CustomerRowValidator();

        return new ImportBatchRow(
            row,
            validator.Validate(row, Now));
    }

    private sealed class TestDbContextFactory
        : IDbContextFactory<CDIPDbContext>
    {
        private readonly PostgreSqlFixture _fixture;

        public TestDbContextFactory(
            PostgreSqlFixture fixture)
        {
            _fixture = fixture;
        }

        public CDIPDbContext CreateDbContext()
        {
            return _fixture.CreateDbContext();
        }

        public Task<CDIPDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(CreateDbContext());
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return Now.AddMinutes(1);
        }
    }
}