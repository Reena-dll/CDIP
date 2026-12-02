using CDIP.Application.Features.Imports.Read;
using CDIP.Domain.Enums;

namespace CDIP.Application.Abstractions.Persistence;

public interface IImportQueries
{
    Task<PagedResult<ImportJobDto>> GetPageAsync(
        int page,
        int pageSize,
        ImportJobStatus? status,
        CancellationToken cancellationToken = default);

    Task<ImportJobDto?> GetByIdAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ImportErrorDto>?> GetErrorsAsync(
        Guid importJobId,
        int page,
        int pageSize,
        ImportErrorType? errorType,
        CancellationToken cancellationToken = default);

    Task<ImportSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task ExportErrorsAsync(
        Guid importJobId,
        Stream destination,
        CancellationToken cancellationToken = default);
}