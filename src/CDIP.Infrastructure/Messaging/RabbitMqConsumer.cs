using System.Text.Json;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CDIP.Infrastructure.Messaging;

public sealed class RabbitMqConsumer
{
    private readonly ConnectionFactory _connectionFactory;
    private readonly ILogger<RabbitMqConsumer> _logger;

    public RabbitMqConsumer(
        ConnectionFactory connectionFactory,
        ILogger<RabbitMqConsumer> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task ConsumeAsync(
        Func<Guid, CancellationToken, Task> handler,
        CancellationToken stoppingToken)
    {
        ArgumentNullException.ThrowIfNull(handler);

        using var sessionCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                stoppingToken);

        var token = sessionCancellation.Token;

        await using var connection =
            await _connectionFactory.CreateConnectionAsync(
                "CDIP.ImportConsumer",
                cancellationToken: token);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: token);

        await channel.QueueDeclareAsync(
            queue: RabbitMqTopology.DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: token);

        await channel.QueueDeclareAsync(
            queue: RabbitMqTopology.ImportQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: token);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: token);

        var sessionEnded = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var consumer = new AsyncEventingBasicConsumer(channel);

        channel.ChannelShutdownAsync += (_, _) =>
        {
            sessionEnded.TrySetResult(true);

            return Task.CompletedTask;
        };

        consumer.UnregisteredAsync += (_, _) =>
        {
            sessionEnded.TrySetResult(true);

            return Task.CompletedTask;
        };

        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                token.ThrowIfCancellationRequested();

                if (!TryReadImportJobId(
                    delivery.Body,
                    out Guid importJobId))
                {
                    _logger.LogError(
                        "Invalid import message. MessageId: {MessageId}",
                        delivery.BasicProperties.MessageId);

                    await channel.BasicRejectAsync(
                        deliveryTag: delivery.DeliveryTag,
                        requeue: false,
                        cancellationToken: token);

                    return;
                }

                _logger.LogInformation(
                    "Import message received. ImportJobId: {ImportJobId}",
                    importJobId);

                try
                {
                    await handler(importJobId, token);
                }
                catch (Exception exception)
                    when (!token.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        exception,
                        "Import processing failed. ImportJobId: {ImportJobId}",
                        importJobId);

                    await Task.Delay(
                        TimeSpan.FromSeconds(5),
                        token);

                    await channel.BasicNackAsync(
                        deliveryTag: delivery.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        cancellationToken: token);

                    return;
                }

                await channel.BasicAckAsync(
                    deliveryTag: delivery.DeliveryTag,
                    multiple: false,
                    cancellationToken: token);

                _logger.LogInformation(
                    "Import message acknowledged. ImportJobId: {ImportJobId}",
                    importJobId);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
                // Unacknowledged messages will be requeued
                // when the channel closes.
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "RabbitMQ consumer delivery failed.");

                sessionEnded.TrySetResult(true);
            }
        };

        try
        {
            await channel.BasicConsumeAsync(
                queue: RabbitMqTopology.ImportQueue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: token);

            _logger.LogInformation(
                "RabbitMQ consumer started. Queue: {Queue}",
                RabbitMqTopology.ImportQueue);

            await sessionEnded.Task.WaitAsync(stoppingToken);

            stoppingToken.ThrowIfCancellationRequested();

            throw new InvalidOperationException(
                "RabbitMQ consumer session ended.");
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown.
        }
        finally
        {
            await sessionCancellation.CancelAsync();
        }
    }

    private static bool TryReadImportJobId(
        ReadOnlyMemory<byte> body,
        out Guid importJobId)
    {
        importJobId = Guid.Empty;

        try
        {
            using var document = JsonDocument.Parse(body);

            return document.RootElement.ValueKind
                    == JsonValueKind.Object

                && document.RootElement.TryGetProperty(
                    "importJobId",
                    out var property)

                && property.ValueKind == JsonValueKind.String

                && property.TryGetGuid(out importJobId)

                && importJobId != Guid.Empty;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}