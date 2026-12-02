using CDIP.Application.Features.Imports.Process;

namespace CDIP.Application.Abstractions.Persistence;

public interface IImportJobProcessingStore
{
    Task<ImportProcessingState?> AcquireAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default);

    Task RenewAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default);

    Task SetTotalRowsAsync(
        Guid importJobId,
        Guid leaseToken,
        int totalRows,
        CancellationToken cancellationToken = default);

    Task CompleteAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default);

    Task FailAsync(
        Guid importJobId,
        Guid leaseToken,
        string reason,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default);


    Task<bool> RegisterFailureAsync(
        Guid importJobId,
        Guid leaseToken,
        string error,
        CancellationToken cancellationToken = default);
}