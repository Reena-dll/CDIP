using CDIP.Application.Features.Imports.Process;

namespace CDIP.Application.Abstractions.Persistence;

public interface IImportBatchWriter
{
    const int BatchSize = 5_000;

    Task<BatchWriteResult> WriteAsync(
        Guid importJobId,
        Guid leaseToken,
        int batchNumber,
        IReadOnlyList<ImportBatchRow> rows,
        CancellationToken cancellationToken = default);
}