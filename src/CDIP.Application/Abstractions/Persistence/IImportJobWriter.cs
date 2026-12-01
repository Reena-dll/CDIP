using CDIP.Domain.Entities;

namespace CDIP.Application.Abstractions.Persistence;

public interface IImportJobWriter
{
    Task CreateWithOutboxAsync(
        ImportJob importJob,
        CancellationToken cancellationToken = default);
}