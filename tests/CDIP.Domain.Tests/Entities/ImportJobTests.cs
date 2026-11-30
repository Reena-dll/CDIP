using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using Xunit;

namespace CDIP.Domain.Tests.Entities;

public sealed class ImportJobTests
{
    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_WithValidArguments_ShouldCreatePendingImportJob()
    {
        // Arrange & Act
        var importJob = CreateImportJob();

        // Assert
        Assert.NotEqual(Guid.Empty, importJob.Id);
        Assert.Equal(7, importJob.Id.Version);

        Assert.Equal(
            "IMP-20261130-000001",
            importJob.ProcessNumber);

        Assert.Equal("customers.csv", importJob.FileName);
        Assert.Equal(150_000L, importJob.FileSize);
        Assert.Equal("test-file-hash", importJob.FileHash);

        Assert.Equal(
            "imports/customers.csv",
            importJob.StorageKey);

        Assert.Equal(
            ImportJobStatus.Pending,
            importJob.Status);

        Assert.Null(importJob.TotalRows);
        Assert.Null(importJob.ProgressPercentage);

        Assert.Equal(0, importJob.ProcessedRows);
        Assert.Equal(0, importJob.SuccessfulRows);
        Assert.Equal(0, importJob.FailedRows);
        Assert.Equal(0, importJob.DuplicateRows);

        Assert.Equal(CreatedAt, importJob.CreatedAt);
        Assert.Equal(CreatedAt, importJob.UpdatedAt);

        Assert.Null(importJob.StartedAt);
        Assert.Null(importJob.CompletedAt);
        Assert.Null(importJob.FailureReason);
    }

    [Theory]
    [InlineData("processNumber", null)]
    [InlineData("processNumber", "")]
    [InlineData("processNumber", " ")]
    [InlineData("fileName", null)]
    [InlineData("fileName", "")]
    [InlineData("fileName", " ")]
    [InlineData("fileHash", null)]
    [InlineData("fileHash", "")]
    [InlineData("fileHash", " ")]
    [InlineData("storageKey", null)]
    [InlineData("storageKey", "")]
    [InlineData("storageKey", " ")]
    public void Constructor_WithInvalidRequiredField_ShouldThrowArgumentException(
        string fieldName,
        string? invalidValue)
    {
        // Act
        var exception = Assert.ThrowsAny<ArgumentException>(() =>
            new ImportJob(
                processNumber: fieldName == "processNumber"
                    ? invalidValue!
                    : "IMP-20261130-000001",

                fileName: fieldName == "fileName"
                    ? invalidValue!
                    : "customers.csv",

                fileSize: 150_000,

                fileHash: fieldName == "fileHash"
                    ? invalidValue!
                    : "test-file-hash",

                storageKey: fieldName == "storageKey"
                    ? invalidValue!
                    : "imports/customers.csv",

                createdAt: CreatedAt));

        // Assert
        Assert.Equal(fieldName, exception.ParamName);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(-100L)]
    public void Constructor_WithInvalidFileSize_ShouldThrowArgumentOutOfRangeException(
        long fileSize)
    {
        // Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => new ImportJob(
                processNumber: "IMP-20261130-000001",
                fileName: "customers.csv",
                fileSize: fileSize,
                fileHash: "test-file-hash",
                storageKey: "imports/customers.csv",
                createdAt: CreatedAt));

        // Assert
        Assert.Equal("fileSize", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNonUtcDate_ShouldConvertDateToUtc()
    {
        // Arrange
        var localDate = new DateTimeOffset(
            2026, 11, 30, 21, 0, 0,
            TimeSpan.FromHours(3));

        // Act
        var importJob = new ImportJob(
            processNumber: "IMP-20261130-000001",
            fileName: "customers.csv",
            fileSize: 150_000,
            fileHash: "test-file-hash",
            storageKey: "imports/customers.csv",
            createdAt: localDate);

        // Assert
        Assert.Equal(CreatedAt, importJob.CreatedAt);
        Assert.Equal(CreatedAt, importJob.UpdatedAt);

        Assert.Equal(TimeSpan.Zero, importJob.CreatedAt.Offset);
        Assert.Equal(TimeSpan.Zero, importJob.UpdatedAt.Offset);
    }


    [Fact]
    public void Start_WithPendingStatus_ShouldTransitionToProcessing() //Başarılı Start testi
    {
        // Arrange
        var importJob = CreateImportJob();
        var startedAt = CreatedAt.AddMinutes(1);

        // Act
        importJob.Start(startedAt);

        // Assert
        Assert.Equal(ImportJobStatus.Processing, importJob.Status);
        Assert.Equal(startedAt, importJob.StartedAt);
        Assert.Equal(startedAt, importJob.UpdatedAt);
        Assert.Equal(CreatedAt, importJob.CreatedAt);

        Assert.Null(importJob.CompletedAt);
        Assert.Null(importJob.FailureReason);
    }


    [Theory]
    [InlineData(ImportJobStatus.Processing)]
    [InlineData(ImportJobStatus.Completed)]
    [InlineData(ImportJobStatus.PartiallyCompleted)]
    [InlineData(ImportJobStatus.Failed)]
    public void Start_WithInvalidStatus_ShouldThrowInvalidOperationException( //Geçersiz durum geçişleri
    ImportJobStatus status)
    {
        // Arrange
        var importJob = CreateImportJob();

        importJob.Start(CreatedAt.AddMinutes(1));

        switch (status)
        {
            case ImportJobStatus.Completed:
                importJob.SetTotalRows(1, CreatedAt.AddMinutes(2));
                importJob.RegisterBatchResult(
                    1, 0, 0, CreatedAt.AddMinutes(3));
                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.PartiallyCompleted:
                importJob.SetTotalRows(1, CreatedAt.AddMinutes(2));
                importJob.RegisterBatchResult(
                    0, 1, 0, CreatedAt.AddMinutes(3));
                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.Failed:
                importJob.Fail(
                    "Test failure",
                    CreatedAt.AddMinutes(2));
                break;
        }

        Assert.Equal(status, importJob.Status);

        var originalStartedAt = importJob.StartedAt;
        var originalUpdatedAt = importJob.UpdatedAt;
        var originalCompletedAt = importJob.CompletedAt;

        // Act
        Assert.Throws<InvalidOperationException>(() =>
            importJob.Start(CreatedAt.AddMinutes(10)));

        // Assert
        Assert.Equal(status, importJob.Status);
        Assert.Equal(originalStartedAt, importJob.StartedAt);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
        Assert.Equal(originalCompletedAt, importJob.CompletedAt);
    }

    [Fact]
    public void Start_WithDateBeforeCreatedAt_ShouldThrowArgumentOutOfRangeException() //Geçersiz başlangıç tarihi
    {
        // Arrange
        var importJob = CreateImportJob();
        var invalidDate = CreatedAt.AddMinutes(-1);

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            importJob.Start(invalidDate));

        // Assert
        Assert.Equal(ImportJobStatus.Pending, importJob.Status);
        Assert.Null(importJob.StartedAt);
        Assert.Equal(CreatedAt, importJob.UpdatedAt);
    }

    [Fact]
    public void Start_WithNonUtcDate_ShouldConvertDateToUtc() // UTC tarih dönüşümü
    {
        // Arrange
        var importJob = CreateImportJob();

        var startedAt = new DateTimeOffset(
            2026, 11, 30, 21, 5, 0,
            TimeSpan.FromHours(3));

        var expectedUtc = CreatedAt.AddMinutes(5);

        // Act
        importJob.Start(startedAt);

        // Assert
        Assert.Equal(expectedUtc, importJob.StartedAt);
        Assert.Equal(expectedUtc, importJob.UpdatedAt);

        Assert.Equal(
            TimeSpan.Zero,
            importJob.StartedAt!.Value.Offset);

        Assert.Equal(
            TimeSpan.Zero,
            importJob.UpdatedAt.Offset);
    }

    [Fact]
    public void Start_WithDateEqualToCreatedAt_ShouldSucceed() // Sınır değer testi
    {
        // Arrange
        var importJob = CreateImportJob();

        // Act
        importJob.Start(CreatedAt);

        // Assert
        Assert.Equal(ImportJobStatus.Processing, importJob.Status);
        Assert.Equal(CreatedAt, importJob.StartedAt);
        Assert.Equal(CreatedAt, importJob.UpdatedAt);
    }


    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5000)]
    [InlineData(1000000)]
    public void SetTotalRows_WithValidTotal_ShouldSetTotalRows( //Geçerli toplam kayıt sayıları
    int totalRows)
    {
        // Arrange
        var importJob = CreateProcessingImportJob();
        var updatedAt = CreatedAt.AddMinutes(2);

        // Act
        importJob.SetTotalRows(totalRows, updatedAt);

        // Assert
        Assert.Equal(totalRows, importJob.TotalRows);
        Assert.Equal(updatedAt, importJob.UpdatedAt);
        Assert.Equal(ImportJobStatus.Processing, importJob.Status);

        Assert.Equal(0, importJob.ProcessedRows);
        Assert.Equal(0, importJob.SuccessfulRows);
        Assert.Equal(0, importJob.FailedRows);
        Assert.Equal(0, importJob.DuplicateRows);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(int.MinValue)]
    public void SetTotalRows_WithNegativeTotal_ShouldThrowArgumentOutOfRangeException( //Negatif toplam kayıt sayısı
    int totalRows)
    {
        // Arrange
        var importJob = CreateProcessingImportJob();
        var originalUpdatedAt = importJob.UpdatedAt;

        // Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            importJob.SetTotalRows(
                totalRows,
                CreatedAt.AddMinutes(2)));

        // Assert
        Assert.Equal("totalRows", exception.ParamName);
        Assert.Null(importJob.TotalRows);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
    }

    [Fact]
    public void SetTotalRows_WithSameTotal_ShouldNotChangeEntity() // Idempotency Testi " Worker A çöktü Worker B devir aldı. Değer aynı olduğu için değişiklik yapmadan devam etti.
    {
        // Arrange
        var importJob = CreateProcessingImportJob();

        importJob.SetTotalRows(
            1_000_000,
            CreatedAt.AddMinutes(2));

        var originalUpdatedAt = importJob.UpdatedAt;

        // Act
        importJob.SetTotalRows(
            1_000_000,
            CreatedAt.AddMinutes(5));

        // Assert
        Assert.Equal(1_000_000, importJob.TotalRows);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
        Assert.Equal(ImportJobStatus.Processing, importJob.Status);
    }


    [Fact]
    public void SetTotalRows_WithDifferentTotal_ShouldThrowInvalidOperationException() //Mevcut toplamı değiştirme girişimi
    {
        // Arrange
        var importJob = CreateProcessingImportJob();

        importJob.SetTotalRows(
            1_000_000,
            CreatedAt.AddMinutes(2));

        var originalUpdatedAt = importJob.UpdatedAt;

        // Act
        Assert.Throws<InvalidOperationException>(() =>
            importJob.SetTotalRows(
                500_000,
                CreatedAt.AddMinutes(3)));

        // Assert
        Assert.Equal(1_000_000, importJob.TotalRows);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
    }

    [Fact]
    public void SetTotalRows_WithPendingStatus_ShouldThrowInvalidOperationException() // Pending durumunda toplam kayıt belirleme
    {
        // Arrange
        var importJob = CreateImportJob();

        // Act
        Assert.Throws<InvalidOperationException>(() =>
            importJob.SetTotalRows(
                5000,
                CreatedAt.AddMinutes(1)));

        // Assert
        Assert.Equal(ImportJobStatus.Pending, importJob.Status);
        Assert.Null(importJob.TotalRows);
        Assert.Equal(CreatedAt, importJob.UpdatedAt);
    }


    [Theory]
    [InlineData(ImportJobStatus.Completed)]
    [InlineData(ImportJobStatus.PartiallyCompleted)]
    [InlineData(ImportJobStatus.Failed)]
    public void SetTotalRows_WithTerminalStatus_ShouldThrowInvalidOperationException( // Nihai durumlarda toplam kayıt belirleme
    ImportJobStatus status)
    {
        // Arrange
        var importJob = CreateProcessingImportJob();

        importJob.SetTotalRows(
            1, CreatedAt.AddMinutes(2));

        switch (status)
        {
            case ImportJobStatus.Completed:
                importJob.RegisterBatchResult(
                    1, 0, 0, CreatedAt.AddMinutes(3));

                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.PartiallyCompleted:
                importJob.RegisterBatchResult(
                    0, 1, 0, CreatedAt.AddMinutes(3));

                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.Failed:
                importJob.Fail(
                    "Test failure",
                    CreatedAt.AddMinutes(3));
                break;
        }

        Assert.Equal(status, importJob.Status);

        var originalUpdatedAt = importJob.UpdatedAt;

        // Act
        Assert.Throws<InvalidOperationException>(() =>
            importJob.SetTotalRows(
                5000,
                CreatedAt.AddMinutes(10)));

        // Assert
        Assert.Equal(status, importJob.Status);
        Assert.Equal(1, importJob.TotalRows);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
    }

    [Fact]
    public void SetTotalRows_WithEarlierDate_ShouldThrowArgumentOutOfRangeException() // Geçersiz güncelleme tarihi
    {
        // Arrange
        var importJob = CreateProcessingImportJob();
        var originalUpdatedAt = importJob.UpdatedAt;

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            importJob.SetTotalRows(
                5000,
                CreatedAt));

        // Assert
        Assert.Null(importJob.TotalRows);
        Assert.Equal(originalUpdatedAt, importJob.UpdatedAt);
        Assert.Equal(ImportJobStatus.Processing, importJob.Status);
    }


    [Fact]
    public void RegisterBatchResult_WithMultipleBatches_ShouldAccumulateCounters()
    {
        // Arrange
        var job = CreateImportJobWithTotalRows(10_000);

        // Act
        job.RegisterBatchResult(
            4500, 300, 200, CreatedAt.AddMinutes(3));

        // Assert
        Assert.Equal(5000, job.ProcessedRows);
        Assert.Equal(4500, job.SuccessfulRows);
        Assert.Equal(300, job.FailedRows);
        Assert.Equal(200, job.DuplicateRows);

        // Act - Second batch
        job.RegisterBatchResult(
            4000, 600, 400, CreatedAt.AddMinutes(4));

        // Assert
        Assert.Equal(10_000, job.ProcessedRows);
        Assert.Equal(8500, job.SuccessfulRows);
        Assert.Equal(900, job.FailedRows);
        Assert.Equal(600, job.DuplicateRows);

        Assert.Equal(
            job.SuccessfulRows + job.FailedRows + job.DuplicateRows,
            job.ProcessedRows);

        Assert.Equal(CreatedAt.AddMinutes(4), job.UpdatedAt);
        Assert.Equal(ImportJobStatus.Processing, job.Status);
    }

    [Theory]
    [InlineData(-1, 0, 0, "successfulRows")]
    [InlineData(0, -1, 0, "failedRows")]
    [InlineData(0, 0, -1, "duplicateRows")]
    public void RegisterBatchResult_WithNegativeCounters_ShouldThrow(
        int successfulRows,
        int failedRows,
        int duplicateRows,
        string parameterName)
    {
        var job = CreateImportJobWithTotalRows(5000);
        var before = GetSnapshot(job);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            job.RegisterBatchResult(
                successfulRows,
                failedRows,
                duplicateRows,
                CreatedAt.AddMinutes(3)));

        Assert.Equal(parameterName, exception.ParamName);
        Assert.Equal(before, GetSnapshot(job));
    }

    [Fact]
    public void RegisterBatchResult_WithEmptyBatch_ShouldThrow()
    {
        var job = CreateImportJobWithTotalRows(5000);
        var before = GetSnapshot(job);

        Assert.Throws<ArgumentException>(() =>
            job.RegisterBatchResult(
                0, 0, 0, CreatedAt.AddMinutes(3)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(5001, 0, 0)]
    [InlineData(int.MaxValue, int.MaxValue, int.MaxValue)]
    public void RegisterBatchResult_WithExceededTotalRows_ShouldThrow(
        int successfulRows,
        int failedRows,
        int duplicateRows)
    {
        var job = CreateImportJobWithTotalRows(5000);
        var before = GetSnapshot(job);

        Assert.Throws<InvalidOperationException>(() =>
            job.RegisterBatchResult(
                successfulRows,
                failedRows,
                duplicateRows,
                CreatedAt.AddMinutes(3)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Fact]
    public void RegisterBatchResult_WithoutTotalRows_ShouldThrow()
    {
        var job = CreateProcessingImportJob();
        var before = GetSnapshot(job);

        Assert.Throws<InvalidOperationException>(() =>
            job.RegisterBatchResult(
                100, 0, 0, CreatedAt.AddMinutes(3)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(ImportJobStatus.Pending)]
    [InlineData(ImportJobStatus.Completed)]
    [InlineData(ImportJobStatus.PartiallyCompleted)]
    [InlineData(ImportJobStatus.Failed)]
    public void RegisterBatchResult_WithInvalidStatus_ShouldThrow(
        ImportJobStatus status)
    {
        var job = CreateJobWithStatus(status);
        var before = GetSnapshot(job);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            job.RegisterBatchResult(
                1, 0, 0, CreatedAt.AddMinutes(10)));

        Assert.Contains("Cannot register batch result", exception.Message);
        Assert.Equal(before, GetSnapshot(job));
    }

    [Fact]
    public void RegisterBatchResult_WithEarlierDate_ShouldThrow()
    {
        var job = CreateImportJobWithTotalRows(5000);
        var before = GetSnapshot(job);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            job.RegisterBatchResult(
                100, 0, 0, CreatedAt));

        Assert.Equal(before, GetSnapshot(job));
    }




    [Theory]
    [InlineData(10, 0, 0, ImportJobStatus.Completed)]
    [InlineData(8, 2, 0, ImportJobStatus.PartiallyCompleted)]
    [InlineData(8, 0, 2, ImportJobStatus.PartiallyCompleted)]
    [InlineData(0, 10, 0, ImportJobStatus.PartiallyCompleted)]
    [InlineData(0, 0, 10, ImportJobStatus.PartiallyCompleted)]
    [InlineData(0, 0, 0, ImportJobStatus.Completed)]
    public void Complete_WithAllRowsProcessed_ShouldSetExpectedStatus(
        int successfulRows,
        int failedRows,
        int duplicateRows,
        ImportJobStatus expectedStatus)
    {
        // Arrange
        int totalRows = successfulRows + failedRows + duplicateRows;

        var job = CreateImportJobWithTotalRows(totalRows);

        if (totalRows > 0)
        {
            job.RegisterBatchResult(
                successfulRows,
                failedRows,
                duplicateRows,
                CreatedAt.AddMinutes(3));
        }

        var completedAt = CreatedAt.AddMinutes(4);

        // Act
        job.Complete(completedAt);

        // Assert
        Assert.Equal(expectedStatus, job.Status);
        Assert.Equal(completedAt, job.CompletedAt);
        Assert.Equal(completedAt, job.UpdatedAt);

        Assert.Equal(totalRows, job.ProcessedRows);
        Assert.Equal(successfulRows, job.SuccessfulRows);
        Assert.Equal(failedRows, job.FailedRows);
        Assert.Equal(duplicateRows, job.DuplicateRows);

        Assert.Equal(100m, job.ProgressPercentage);
        Assert.Null(job.FailureReason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    public void Complete_WithoutAllRowsProcessed_ShouldThrow(
        int? totalRows)
    {
        var job = CreateProcessingImportJob();

        if (totalRows.HasValue)
        {
            job.SetTotalRows(
                totalRows.Value, CreatedAt.AddMinutes(2));

            job.RegisterBatchResult(
                1, 0, 0, CreatedAt.AddMinutes(3));
        }

        var before = GetSnapshot(job);

        Assert.Throws<InvalidOperationException>(() =>
            job.Complete(CreatedAt.AddMinutes(4)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(ImportJobStatus.Pending)]
    [InlineData(ImportJobStatus.Completed)]
    [InlineData(ImportJobStatus.PartiallyCompleted)]
    [InlineData(ImportJobStatus.Failed)]
    public void Complete_WithInvalidStatus_ShouldThrow(
        ImportJobStatus status)
    {
        var job = CreateJobWithStatus(status);
        var before = GetSnapshot(job);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            job.Complete(CreatedAt.AddMinutes(10)));

        Assert.Contains("Cannot complete an import job", exception.Message);
        Assert.Equal(before, GetSnapshot(job));
    }

    [Fact]
    public void Complete_WithEarlierDate_ShouldThrow()
    {
        var job = CreateImportJobWithTotalRows(1);

        job.RegisterBatchResult(
            1, 0, 0, CreatedAt.AddMinutes(3));

        var before = GetSnapshot(job);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            job.Complete(CreatedAt));

        Assert.Equal(before, GetSnapshot(job));
    }


    [Theory]
    [InlineData(ImportJobStatus.Pending)]
    [InlineData(ImportJobStatus.Processing)]
    public void Fail_WithValidStatus_ShouldTransitionToFailed(
    ImportJobStatus status)
    {
        var job = CreateJobWithStatus(status);

        if (status == ImportJobStatus.Processing)
        {
            job.RegisterBatchResult(
                1, 0, 0, CreatedAt.AddMinutes(3));
        }

        var failedAt = CreatedAt.AddMinutes(5);
        var originalProcessedRows = job.ProcessedRows;
        var originalSuccessfulRows = job.SuccessfulRows;
        var originalStartedAt = job.StartedAt;

        // Act
        job.Fail("Unrecoverable failure", failedAt);

        // Assert
        Assert.Equal(ImportJobStatus.Failed, job.Status);
        Assert.Equal("Unrecoverable failure", job.FailureReason);
        Assert.Equal(failedAt, job.CompletedAt);
        Assert.Equal(failedAt, job.UpdatedAt);

        Assert.Equal(originalProcessedRows, job.ProcessedRows);
        Assert.Equal(originalSuccessfulRows, job.SuccessfulRows);
        Assert.Equal(originalStartedAt, job.StartedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Fail_WithInvalidReason_ShouldThrow(string? reason)
    {
        var job = CreateProcessingImportJob();
        var before = GetSnapshot(job);

        var exception = Assert.ThrowsAny<ArgumentException>(() =>
            job.Fail(reason!, CreatedAt.AddMinutes(3)));

        Assert.Equal("reason", exception.ParamName);
        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(ImportJobStatus.Completed)]
    [InlineData(ImportJobStatus.PartiallyCompleted)]
    [InlineData(ImportJobStatus.Failed)]
    public void Fail_WithTerminalStatus_ShouldThrow(
        ImportJobStatus status)
    {
        var job = CreateJobWithStatus(status);
        var before = GetSnapshot(job);

        Assert.Throws<InvalidOperationException>(() =>
            job.Fail("Test failure", CreatedAt.AddMinutes(10)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(ImportJobStatus.Pending)]
    [InlineData(ImportJobStatus.Processing)]
    public void Fail_WithEarlierDate_ShouldThrow(
        ImportJobStatus status)
    {
        var job = CreateJobWithStatus(status);
        var before = GetSnapshot(job);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            job.Fail("Test failure", CreatedAt.AddMinutes(-1)));

        Assert.Equal(before, GetSnapshot(job));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, 0, 0)]
    [InlineData(3, 1, 3333)]
    [InlineData(1_000_000, 999_999, 9999)]
    [InlineData(100, 100, 10000)]
    public void ProgressPercentage_ShouldReturnExpectedPercentage(
    int totalRows,
    int processedRows,
    int expectedHundredths)
    {
        // Arrange
        var job = CreateImportJobWithTotalRows(totalRows);

        if (processedRows > 0)
        {
            job.RegisterBatchResult(
                processedRows, 0, 0, CreatedAt.AddMinutes(3));
        }

        decimal expectedPercentage = expectedHundredths / 100m;

        // Act
        var result = job.ProgressPercentage;

        // Assert
        Assert.Equal(expectedPercentage, result);
    }

    [Fact]
    public void ProgressPercentage_WithFailedJob_ShouldPreserveProgress()
    {
        var job = CreateJobWithStatus(ImportJobStatus.Failed);

        Assert.Equal(ImportJobStatus.Failed, job.Status);
        Assert.Equal(50m, job.ProgressPercentage);
    }
    private static ImportJob CreateImportJob()
    {
        return new ImportJob(
            processNumber: "IMP-20261130-000001",
            fileName: "customers.csv",
            fileSize: 150_000,
            fileHash: "test-file-hash",
            storageKey: "imports/customers.csv",
            createdAt: CreatedAt);
    }


    private static ImportJob CreateProcessingImportJob()
    {
        var importJob = CreateImportJob();

        importJob.Start(CreatedAt.AddMinutes(1));

        return importJob;
    }


    private static ImportJob CreateImportJobWithTotalRows(int totalRows)
    {
        var importJob = CreateProcessingImportJob();

        importJob.SetTotalRows(
            totalRows, CreatedAt.AddMinutes(2));

        return importJob;
    }

    private static ImportJob CreateJobWithStatus(ImportJobStatus status)
    {
        if (status == ImportJobStatus.Pending)
            return CreateImportJob();

        var importJob = CreateImportJobWithTotalRows(2);

        switch (status)
        {
            case ImportJobStatus.Completed:
                importJob.RegisterBatchResult(
                    2, 0, 0, CreatedAt.AddMinutes(3));
                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.PartiallyCompleted:
                importJob.RegisterBatchResult(
                    1, 1, 0, CreatedAt.AddMinutes(3));
                importJob.Complete(CreatedAt.AddMinutes(4));
                break;

            case ImportJobStatus.Failed:
                importJob.RegisterBatchResult(
                    1, 0, 0, CreatedAt.AddMinutes(3));
                importJob.Fail(
                    "Test failure", CreatedAt.AddMinutes(4));
                break;
        }

        return importJob;
    }

    private static (
        ImportJobStatus Status,
        int? TotalRows,
        int ProcessedRows,
        int SuccessfulRows,
        int FailedRows,
        int DuplicateRows,
        string? FailureReason,
        DateTimeOffset UpdatedAt,
        DateTimeOffset? StartedAt,
        DateTimeOffset? CompletedAt
    ) GetSnapshot(ImportJob job)
    {
        return (
            job.Status,
            job.TotalRows,
            job.ProcessedRows,
            job.SuccessfulRows,
            job.FailedRows,
            job.DuplicateRows,
            job.FailureReason,
            job.UpdatedAt,
            job.StartedAt,
            job.CompletedAt
        );
    }

}