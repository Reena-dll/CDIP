using CDIP.Domain.Enums;
using CDIP.Domain.ValueObjects;

namespace CDIP.Domain.Entities;

public sealed class ImportError
{
    public Guid Id { get; private set; }
    public Guid ImportJobId { get; private set; }

    public int RowNumber { get; private set; }
    public string? CustomerId { get; private set; }

    public ImportErrorType ErrorType { get; private set; }

    public string OriginalRowData { get; private set; }

    public IReadOnlyList<ImportErrorDetail> Details { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public ImportError(
        Guid importJobId,
        int rowNumber,
        string? customerId,
        ImportErrorType errorType,
        string originalRowData,
        IEnumerable<ImportErrorDetail> details,
        DateTimeOffset createdAt)
    {
        if (importJobId == Guid.Empty)
        {
            throw new ArgumentException(
                "Import job ID cannot be empty.",
                nameof(importJobId));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rowNumber);

        if (!Enum.IsDefined(errorType))
        {
            throw new ArgumentOutOfRangeException(nameof(errorType));
        }

        ArgumentNullException.ThrowIfNull(originalRowData);
        ArgumentNullException.ThrowIfNull(details);

        var errorDetails = details.ToArray();

        if (errorDetails.Length == 0 ||
            errorDetails.Any(detail => detail is null))
        {
            throw new ArgumentException(
                "At least one valid error detail is required.",
                nameof(details));
        }

        Id = Guid.CreateVersion7();
        ImportJobId = importJobId;

        RowNumber = rowNumber;

        CustomerId = string.IsNullOrWhiteSpace(customerId)
            ? null
            : customerId.Trim();

        ErrorType = errorType;
        OriginalRowData = originalRowData;

        Details = Array.AsReadOnly(errorDetails);

        CreatedAt = createdAt.ToUniversalTime();
    }


    private ImportError()
    {
        OriginalRowData = null!;
        Details = Array.Empty<ImportErrorDetail>();
    }

}