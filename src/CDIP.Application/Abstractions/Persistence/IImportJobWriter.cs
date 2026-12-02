using CDIP.Domain.Entities;

namespace CDIP.Application.Abstractions.Persistence;

public interface IImportJobWriter
{
    Task<ImportJob> CreateWithOutboxAsync(
        ImportJob importJob,
        CancellationToken cancellationToken = default);
}