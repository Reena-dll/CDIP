using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using CDIP.Domain.ValueObjects;
using CDIP.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using System.Text.Json;
using CDIP.Infrastructure.Persistence.Services;

namespace CDIP.Infrastructure.Tests.Persistence;

public sealed class PersistenceTests
    : IClassFixture<PostgreSqlFixture>
{
    private readonly PostgreSqlFixture _fixture;

    private static readonly DateTimeOffset Now =
        new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    public PersistenceTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // CUSTOMER INSERT & READ

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Customer_ShouldPersistAndRestore(
        bool includeOptionalFields)
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var customer = CreateCustomer(
            includeOptionalFields: includeOptionalFields);

        db.Customers.Add(customer);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var saved = await db.Customers
            .SingleAsync(x => x.Id == customer.Id);

        Assert.Equal(customer.Id, saved.Id);
        Assert.Equal(customer.CustomerId, saved.CustomerId);
        Assert.Equal(customer.FirstName, saved.FirstName);
        Assert.Equal(customer.LastName, saved.LastName);
        Assert.Equal(customer.NationalId, saved.NationalId);
        Assert.Equal(customer.Email, saved.Email);
        Assert.Equal(customer.Phone, saved.Phone);
        Assert.Equal(customer.BirthDate, saved.BirthDate);
        Assert.Equal(customer.CreatedDate, saved.CreatedDate);

        Assert.NotSame(customer, saved);
        Assert.Equal(7, saved.Id.Version);
        Assert.Equal(TimeSpan.Zero, saved.CreatedDate.Offset);
    }

    // CUSTOMER UNIQUE INDEXES

    [Theory]
    [InlineData(
        "CustomerId",
        "uq_customers_customer_id")]
    [InlineData(
        "NationalId",
        "uq_customers_national_id")]
    [InlineData(
        "Email",
        "uq_customers_email")]
    public async Task Customer_WithDuplicateField_ShouldFail(
        string duplicateField,
        string expectedIndex)
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var first = CreateCustomer();

        db.Customers.Add(first);

        await db.SaveChangesAsync();

        var second = CreateCustomer(
            customerId: duplicateField == "CustomerId"
                ? first.CustomerId
                : "CUS-000002",

            nationalId: duplicateField == "NationalId"
                ? first.NationalId.Value
                : "19090909018",

            email: duplicateField == "Email"
                ? "Customer@EXAMPLE.COM"
                : "second@example.com");

        db.Customers.Add(second);

        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());

        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        Assert.Equal(
            expectedIndex,
            postgresException.ConstraintName);
    }

    // IMPORT JOB INSERT & READ

    [Fact]
    public async Task ImportJob_ShouldPersistAndRestore()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var job = CreateImportJob();

        job.Start(Now.AddMinutes(1));

        job.SetTotalRows(
            10,
            Now.AddMinutes(2));

        job.RegisterBatchResult(
            2,
            1,
            1,
            Now.AddMinutes(3));

        db.ImportJobs.Add(job);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var saved = await db.ImportJobs
            .SingleAsync(x => x.Id == job.Id);

        Assert.NotSame(job, saved);
        Assert.Equal(job.Id, saved.Id);
        Assert.Equal(job.ProcessNumber, saved.ProcessNumber);
        Assert.Equal(job.FileName, saved.FileName);
        Assert.Equal(job.FileSize, saved.FileSize);
        Assert.Equal(job.FileHash, saved.FileHash);
        Assert.Equal(job.StorageKey, saved.StorageKey);

        Assert.Equal(ImportJobStatus.Processing, saved.Status);

        Assert.Equal(10, saved.TotalRows);
        Assert.Equal(4, saved.ProcessedRows);
        Assert.Equal(2, saved.SuccessfulRows);
        Assert.Equal(1, saved.FailedRows);
        Assert.Equal(1, saved.DuplicateRows);

        Assert.Equal(
            job.ProgressPercentage,
            saved.ProgressPercentage);

        Assert.Equal(job.CreatedAt, saved.CreatedAt);
        Assert.Equal(job.StartedAt, saved.StartedAt);
        Assert.Equal(job.UpdatedAt, saved.UpdatedAt);

        Assert.Null(saved.CompletedAt);
        Assert.Null(saved.FailureReason);
    }

    // IMPORT ERROR & JSONB

    [Fact]
    public async Task ImportError_ShouldPersistJsonDetails()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var job = CreateImportJob();

        db.ImportJobs.Add(job);

        await db.SaveChangesAsync();

        var error = CreateImportError(job.Id);

        db.ImportErrors.Add(error);

        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        var saved = await db.ImportErrors
            .SingleAsync(x => x.Id == error.Id);

        Assert.NotSame(error, saved);

        Assert.Equal(error.Id, saved.Id);
        Assert.Equal(error.ImportJobId, saved.ImportJobId);
        Assert.Equal(error.RowNumber, saved.RowNumber);
        Assert.Equal(error.CustomerId, saved.CustomerId);
        Assert.Equal(error.ErrorType, saved.ErrorType);
        Assert.Equal(error.OriginalRowData, saved.OriginalRowData);
        Assert.Equal(error.CreatedAt, saved.CreatedAt);

        Assert.Equal(2, saved.Details.Count);

        Assert.Equal(error.Details[0], saved.Details[0]);
        Assert.Equal(error.Details[1], saved.Details[1]);
    }

    // IMPORT ERROR UNIQUE INDEX

    [Fact]
    public async Task ImportError_WithDuplicateRow_ShouldFail()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var job = CreateImportJob();

        db.ImportJobs.Add(job);

        await db.SaveChangesAsync();

        var first = CreateImportError(job.Id);

        db.ImportErrors.Add(first);

        await db.SaveChangesAsync();

        var second = CreateImportError(job.Id);

        db.ImportErrors.Add(second);

        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());

        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        Assert.Equal(
            "uq_import_errors_job_row",
            postgresException.ConstraintName);
    }

    // FOREIGN KEY

    [Fact]
    public async Task ImportError_WithInvalidImportJobId_ShouldFail()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var error = CreateImportError(Guid.CreateVersion7());

        db.ImportErrors.Add(error);

        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => db.SaveChangesAsync());

        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.ForeignKeyViolation,
            postgresException.SqlState);

        Assert.Equal(
            "fk_import_errors_import_jobs",
            postgresException.ConstraintName);
    }

    // CHECK CONSTRAINT

    [Fact]
    public async Task ImportJob_WithInconsistentCounters_ShouldFail()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var job = CreateImportJob();

        db.ImportJobs.Add(job);

        await db.SaveChangesAsync();

        var exception =
            await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE import_jobs
                    SET processed_rows = 1
                    WHERE id = {job.Id}
                    """));

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            "ck_import_jobs_row_consistency",
            exception.ConstraintName);
    }

    // TRANSACTION ROLLBACK

    [Fact]
    public async Task Transaction_WhenRolledBack_ShouldNotPersistData()
    {
        var customer = CreateCustomer();

        var job = CreateImportJob();

        var error = CreateImportError(job.Id);

        await using (var db = _fixture.CreateDbContext())
        {
            await using var transaction =
                await db.Database.BeginTransactionAsync();

            db.Customers.Add(customer);
            db.ImportJobs.Add(job);
            db.ImportErrors.Add(error);

            await db.SaveChangesAsync();

            Assert.True(
                await db.Customers.AnyAsync(
                    x => x.Id == customer.Id));

            Assert.True(
                await db.ImportJobs.AnyAsync(
                    x => x.Id == job.Id));

            Assert.True(
                await db.ImportErrors.AnyAsync(
                    x => x.Id == error.Id));

            await transaction.RollbackAsync();
        }

        await using var verificationDb =
            _fixture.CreateDbContext();

        Assert.False(
            await verificationDb.Customers.AnyAsync(
                x => x.Id == customer.Id));

        Assert.False(
            await verificationDb.ImportJobs.AnyAsync(
                x => x.Id == job.Id));

        Assert.False(
            await verificationDb.ImportErrors.AnyAsync(
                x => x.Id == error.Id));
    }

    // TEST DATA HELPERS

    private static Customer CreateCustomer(
        string customerId = "CUS-000001",
        string nationalId = "10000000146",
        string email = "Customer@example.com",
        bool includeOptionalFields = true)
    {
        return new Customer(
            customerId: customerId,
            firstName: "Test",
            lastName: "Customer",
            nationalId: NationalId.Create(nationalId),
            email: Email.Create(email),
            phone: includeOptionalFields
                ? PhoneNumber.Create("05551234567")
                : null,
            birthDate: includeOptionalFields
                ? new DateOnly(1995, 5, 15)
                : null,
            createdDate: new DateTimeOffset(
                2020, 1, 1, 12, 0, 0, TimeSpan.Zero),
            validationTime: Now);
    }

    private static ImportJob CreateImportJob()
    {
        return new ImportJob(
            processNumber: "IMP-20261130-000001",
            fileName: "customers.csv",
            fileSize: 150_000,
            fileHash: new string('a', 64),
            storageKey: "imports/customers.csv",
            createdAt: Now);
    }

    private static ImportError CreateImportError(
        Guid importJobId)
    {
        return new ImportError(
            importJobId: importJobId,
            rowNumber: 1,
            customerId: "CUS-000001",
            errorType: ImportErrorType.Validation,
            originalRowData: "sample-row",
            details: new[]
            {
                new ImportErrorDetail(
                    "INVALID_EMAIL",
                    "Invalid email address.",
                    "Email"),

                new ImportErrorDetail(
                    "INVALID_PHONE",
                    "Invalid phone number.",
                    "Phone")
            },
            createdAt: Now);
    }

    [Fact]
    public async Task ProcessNumberGenerator_ShouldGenerateUniqueNumbers()
    {
        await using var db = _fixture.CreateDbContext();

        var generator = new ProcessNumberGenerator(db);

        var first = await generator.GenerateAsync(Now);

        var second = await generator.GenerateAsync(Now);

        Assert.StartsWith("IMP-20261130-", first);
        Assert.StartsWith("IMP-20261130-", second);

        Assert.NotEqual(first, second);

        long firstNumber = long.Parse(first.Split('-')[2]);

        long secondNumber = long.Parse(second.Split('-')[2]);

        Assert.True(secondNumber > firstNumber);
    }

    [Fact]
    public async Task ImportJobWriter_ShouldCreateJobAndOutboxMessage()
    {
        await using var db = _fixture.CreateDbContext();

        await using var transaction =
            await db.Database.BeginTransactionAsync();

        var writer = new ImportJobWriter(db);

        var job = CreateImportJob();

        await writer.CreateWithOutboxAsync(job);

        db.ChangeTracker.Clear();

        var savedJob = await db.ImportJobs
            .SingleAsync(x => x.Id == job.Id);

        var message = await db.OutboxMessages
            .SingleAsync();

        Assert.Equal(job.Id, savedJob.Id);

        Assert.Equal("ImportRequested", message.MessageType);

        Assert.Null(message.PublishedAt);

        Assert.Null(message.LastError);

        Assert.Equal(0, message.RetryCount);

        Assert.Equal(job.CreatedAt, message.CreatedAt);

        Assert.Equal(job.CreatedAt, message.NextRetryAt);

        using var payload = JsonDocument.Parse(message.Payload);

        Assert.Equal(
            job.Id,
            payload.RootElement
                .GetProperty("importJobId")
                .GetGuid());

        await transaction.RollbackAsync();
    }
}