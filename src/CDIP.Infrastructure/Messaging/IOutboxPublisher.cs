using CDIP.Infrastructure.Persistence.Models;

namespace CDIP.Infrastructure.Messaging;

public interface IOutboxPublisher
{
    Task PublishAsync(
        OutboxMessage message,
        CancellationToken cancellationToken = default);
}