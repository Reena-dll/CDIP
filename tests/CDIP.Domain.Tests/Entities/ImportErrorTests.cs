using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using CDIP.Domain.ValueObjects;
using Xunit;

namespace CDIP.Domain.Tests.Entities;

public sealed class ImportErrorTests
{
    private static readonly Guid ImportJobId =
        Guid.CreateVersion7();

    private static readonly DateTimeOffset CreatedAt =
        new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ImportErrorType.Validation)]
    [InlineData(ImportErrorType.Duplicate)]
    public void Constructor_WithValidArguments_ShouldCreateError(
        ImportErrorType errorType)
    {
        var error = CreateError(errorType: errorType);

        Assert.NotEqual(Guid.Empty, error.Id);
        Assert.Equal(7, error.Id.Version);

        Assert.Equal(ImportJobId, error.ImportJobId);
        Assert.Equal(1250, error.RowNumber);
        Assert.Equal("CUS-001250", error.CustomerId);
        Assert.Equal(errorType, error.ErrorType);
        Assert.Equal("sample-row", error.OriginalRowData);
        Assert.Equal(CreatedAt, error.CreatedAt);

        Assert.Single(error.Details);
    }

    [Fact]
    public void Constructor_WithEmptyImportJobId_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            CreateError(importJobId: Guid.Empty));

        Assert.Equal("importJobId", exception.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WithInvalidRowNumber_ShouldThrow(
        int rowNumber)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateError(rowNumber: rowNumber));

        Assert.Equal("rowNumber", exception.ParamName);
    }

    [Theory]
    [InlineData((ImportErrorType)0)]
    [InlineData((ImportErrorType)99)]
    public void Constructor_WithInvalidErrorType_ShouldThrow(
        ImportErrorType errorType)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => CreateError(errorType: errorType));

        Assert.Equal("errorType", exception.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WithMissingCustomerId_ShouldSucceed(
        string? customerId)
    {
        var error = CreateError(customerId: customerId);

        Assert.Null(error.CustomerId);
    }

    [Fact]
    public void Constructor_WithoutErrorDetails_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            CreateError(details: Array.Empty<ImportErrorDetail>()));

        Assert.Equal("details", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithNullErrorDetail_ShouldThrow()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            CreateError(details: new ImportErrorDetail[] { null! }));

        Assert.Equal("details", exception.ParamName);
    }

    [Fact]
    public void Constructor_WithMultipleErrors_ShouldStoreAllDetails()
    {
        var details = new[]
        {
            new ImportErrorDetail(
                "INVALID_EMAIL", "Invalid email.", "Email"),

            new ImportErrorDetail(
                "INVALID_PHONE", "Invalid phone.", "Phone")
        };

        var error = CreateError(details: details);

        Assert.Equal(2, error.Details.Count);
        Assert.Equal(details[0], error.Details[0]);
        Assert.Equal(details[1], error.Details[1]);
    }

    [Fact]
    public void Constructor_ShouldProtectDetailsFromExternalChanges()
    {
        var details = new List<ImportErrorDetail>
        {
            new("INVALID_EMAIL", "Invalid email.", "Email")
        };

        var error = CreateError(details: details);

        details.Clear();

        Assert.Single(error.Details);
    }

    [Fact]
    public void Constructor_WithNonUtcDate_ShouldConvertToUtc()
    {
        var localDate = CreatedAt.ToOffset(TimeSpan.FromHours(3));

        var error = CreateError(createdAt: localDate);

        Assert.Equal(CreatedAt, error.CreatedAt);
        Assert.Equal(TimeSpan.Zero, error.CreatedAt.Offset);
    }

    private static ImportError CreateError(
        Guid? importJobId = null,
        int rowNumber = 1250,
        string? customerId = "CUS-001250",
        ImportErrorType errorType = ImportErrorType.Validation,
        IEnumerable<ImportErrorDetail>? details = null,
        DateTimeOffset? createdAt = null)
    {
        return new ImportError(
            importJobId: importJobId ?? ImportJobId,
            rowNumber: rowNumber,
            customerId: customerId,
            errorType: errorType,
            originalRowData: "sample-row",
            details: details ?? new[]
            {
                new ImportErrorDetail(
                    "INVALID_EMAIL",
                    "Invalid email.",
                    "Email")
            },
            createdAt: createdAt ?? CreatedAt);
    }
}