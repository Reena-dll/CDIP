namespace CDIP.Application.Features.Imports.Process;

public sealed record ImportProcessingState(
    Guid LeaseToken,
    string StorageKey,
    string FileHash,
    int? TotalRows,
    int ProcessedRows,
    int NextBatchNumber,
    DateTimeOffset ValidationTime);