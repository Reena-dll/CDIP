using CDIP.Domain.Entities;
using CDIP.Infrastructure.Messaging;
using CDIP.Infrastructure.Persistence.Models;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;
using Xunit;

namespace CDIP.Infrastructure.Tests.Messaging;

public sealed class RabbitMqConsumerTests
{
    [Fact]
    public async Task Consumer_ShouldRetryAcknowledgeAndRequeue()
    {
        await using var rabbitMq =
            new RabbitMqBuilder("rabbitmq:4.3-management")
                .Build();

        await rabbitMq.StartAsync();

        var factory = new ConnectionFactory
        {
            Uri = new Uri(rabbitMq.GetConnectionString()),
            AutomaticRecoveryEnabled = false
        };

        await using var publisher =
            new RabbitMqPublisher(factory);

        var firstJob = CreateImportJob(1);
        var secondJob = CreateImportJob(2);

        await publisher.PublishAsync(
            OutboxMessage.CreateImportRequested(firstJob));

        var consumer = new RabbitMqConsumer(
            factory,
            NullLogger<RabbitMqConsumer>.Instance);

        int attemptCount = 0;

        var firstJobProcessed = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var secondJobReceived = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancellation = new CancellationTokenSource();

        var consumerTask = consumer.ConsumeAsync(
            async (importJobId, token) =>
            {
                if (importJobId == firstJob.Id)
                {
                    int attempt = Interlocked.Increment(
                        ref attemptCount);

                    if (attempt == 1)
                    {
                        throw new IOException(
                            "Simulated processing failure.");
                    }

                    firstJobProcessed.TrySetResult(true);

                    return;
                }

                if (importJobId == secondJob.Id)
                {
                    secondJobReceived.TrySetResult(true);

                    await Task.Delay(
                        Timeout.InfiniteTimeSpan,
                        token);

                    return;
                }

                throw new InvalidOperationException(
                    "Unexpected import job.");
            },
            cancellation.Token);

        try
        {
            await firstJobProcessed.Task.WaitAsync(
                TimeSpan.FromSeconds(30));

            Assert.Equal(
                2,
                Volatile.Read(ref attemptCount));

            await publisher.PublishAsync(
                OutboxMessage.CreateImportRequested(secondJob));

            await secondJobReceived.Task.WaitAsync(
                TimeSpan.FromSeconds(30));
        }
        finally
        {
            cancellation.Cancel();

            await consumerTask.WaitAsync(
                TimeSpan.FromSeconds(30));
        }

        // The first job was acknowledged.
        // The second job was interrupted before acknowledgement.

        await using var connection =
            await factory.CreateConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        var delivery = await channel.BasicGetAsync(
            RabbitMqTopology.ImportQueue,
            autoAck: true);

        Assert.NotNull(delivery);

        Assert.True(delivery.Redelivered);

        using var document =
            System.Text.Json.JsonDocument.Parse(delivery.Body);

        Assert.Equal(
            secondJob.Id,
            document.RootElement
                .GetProperty("importJobId")
                .GetGuid());

        Assert.Null(await channel.BasicGetAsync(
            RabbitMqTopology.ImportQueue,
            autoAck: true));
    }

    private static ImportJob CreateImportJob(int number)
    {
        return new ImportJob(
            processNumber: $"IMP-20261201-{number:D6}",
            fileName: "customers.csv",
            fileSize: 100,
            fileHash: new string('a', 64),
            storageKey: $"{Guid.CreateVersion7():N}.csv",
            createdAt: new DateTimeOffset(
                2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    }
}