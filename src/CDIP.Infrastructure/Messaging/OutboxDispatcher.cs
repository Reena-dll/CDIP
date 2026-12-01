using CDIP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CDIP.Infrastructure.Messaging;

public sealed class OutboxDispatcher
{
    private readonly CDIPDbContext _dbContext;
    private readonly IOutboxPublisher _publisher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxDispatcher> _logger;

    public OutboxDispatcher(
        CDIPDbContext dbContext,
        IOutboxPublisher publisher,
        TimeProvider timeProvider,
        ILogger<OutboxDispatcher> logger)
    {
        _dbContext = dbContext;
        _publisher = publisher;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<bool> DispatchNextAsync(
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var messages = await _dbContext.OutboxMessages
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM outbox_messages
                WHERE published_at IS NULL
                  AND next_retry_at <= {now}
                ORDER BY next_retry_at, created_at, id
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """) //İleride birden fazla Worker instance'ımız çalışabilir. İkisinin de aynı Outbox kaydını aynı anda seçmesini istemiyoruz.
            .ToListAsync(cancellationToken);

        var message = messages.SingleOrDefault();

        if (message is null)
        {
            await transaction.CommitAsync(cancellationToken);

            return false;
        }

        try
        {
            await _publisher.PublishAsync(
                message,
                cancellationToken);

            message.MarkPublished(
                _timeProvider.GetUtcNow());
        }
        catch (Exception exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            message.RegisterFailure(
                exception.GetType().Name,
                _timeProvider.GetUtcNow());

            _logger.LogWarning(
                "Outbox publish failed. MessageId: {MessageId}, " +
                "RetryCount: {RetryCount}, ErrorType: {ErrorType}",
                message.Id,
                message.RetryCount,
                exception.GetType().Name);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        if (message.PublishedAt.HasValue)
        {
            _logger.LogInformation(
                "Outbox message published. MessageId: {MessageId}",
                message.Id);
        }

        return true;
    }
}