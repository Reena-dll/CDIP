using CDIP.Domain.Enums;

namespace CDIP.Application.Features.Imports.Read;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long TotalCount)
{
    public long TotalPages =>
        (TotalCount + PageSize - 1) / PageSize;

    public bool HasNextPage => Page < TotalPages;
}

public sealed record ImportJobDto(
    Guid Id,
    string ProcessNumber,
    string FileName,
    long FileSize,
    ImportJobStatus Status,
    int? TotalRows,
    int ProcessedRows,
    int SuccessfulRows,
    int FailedRows,
    int DuplicateRows,
    decimal? ProgressPercentage,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    double? DurationSeconds);

public sealed record ImportErrorDetailDto(
    string ErrorCode,
    string ErrorMessage,
    string? InvalidField);

public sealed record ImportErrorDto(
    Guid Id,
    int RowNumber,
    string? CustomerId,
    ImportErrorType ErrorType,
    string OriginalRowData,
    IReadOnlyList<ImportErrorDetailDto> Details,
    DateTimeOffset CreatedAt);

public sealed record ImportSummaryDto(
    long TotalImports,
    long PendingImports,
    long ProcessingImports,
    long CompletedImports,
    long PartiallyCompletedImports,
    long FailedImports,
    long ProcessedRows,
    long SuccessfulRows,
    long FailedRows,
    long DuplicateRows);