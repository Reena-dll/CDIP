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

    [Fact]
    public async Task Consumer_WithInvalidMessage_ShouldDeadLetter()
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

        var policy = await rabbitMq.ExecAsync(new[]
        {
        "rabbitmqctl",
        "set_policy",
        "-p",
        factory.VirtualHost,
        "cdip-import-dlx",
        "^cdip[.]import[.]requested$",
        """
        {"dead-letter-exchange":"","dead-letter-routing-key":"cdip.import.dead"}
        """,
        "--apply-to",
        "queues"
    });

        Assert.Equal(0, policy.ExitCode);

        await using var connection =
            await factory.CreateConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            RabbitMqTopology.ImportQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.QueueDeclareAsync(
            RabbitMqTopology.DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: RabbitMqTopology.ImportQueue,
            mandatory: true,
            basicProperties: new BasicProperties
            {
                Persistent = true
            },
            body: System.Text.Encoding.UTF8.GetBytes("invalid-json"));

        var consumer = new RabbitMqConsumer(
            factory,
            NullLogger<RabbitMqConsumer>.Instance);

        int handlerCalls = 0;

        using var cancellation = new CancellationTokenSource();

        var consumerTask = consumer.ConsumeAsync(
            (_, _) =>
            {
                Interlocked.Increment(ref handlerCalls);

                return Task.CompletedTask;
            },
            cancellation.Token);

        try
        {
            using var timeout =
                new CancellationTokenSource(TimeSpan.FromSeconds(30));

            BasicGetResult? delivery = null;

            while (delivery is null)
            {
                timeout.Token.ThrowIfCancellationRequested();

                delivery = await channel.BasicGetAsync(
                    RabbitMqTopology.DeadLetterQueue,
                    autoAck: true,
                    cancellationToken: timeout.Token);

                if (delivery is null)
                {
                    await Task.Delay(100, timeout.Token);
                }
            }

            Assert.Equal(
                "invalid-json",
                System.Text.Encoding.UTF8.GetString(
                    delivery.Body.Span));

            Assert.Equal(0, Volatile.Read(ref handlerCalls));
        }
        finally
        {
            cancellation.Cancel();

            await consumerTask.WaitAsync(
                TimeSpan.FromSeconds(30));
        }
    }

    [Fact]
    public async Task Consumers_ShouldProcessDifferentJobsConcurrently()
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

        await publisher.PublishAsync(
            OutboxMessage.CreateImportRequested(secondJob));

        var consumer = new RabbitMqConsumer(
            factory,
            NullLogger<RabbitMqConsumer>.Instance);

        var receivedJobs =
            new System.Collections.Concurrent
                .ConcurrentDictionary<Guid, byte>();

        var bothReceived = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var cancellation =
            new CancellationTokenSource();

        async Task ProcessAsync(
            Guid importJobId,
            CancellationToken token)
        {
            receivedJobs.TryAdd(importJobId, 0);

            if (receivedJobs.Count == 2)
            {
                bothReceived.TrySetResult(true);
            }

            // Keep both imports active simultaneously.
            await Task.Delay(
                Timeout.InfiniteTimeSpan,
                token);
        }

        var firstConsumer = consumer.ConsumeAsync(
            ProcessAsync,
            cancellation.Token);

        var secondConsumer = consumer.ConsumeAsync(
            ProcessAsync,
            cancellation.Token);

        try
        {
            await bothReceived.Task.WaitAsync(
                TimeSpan.FromSeconds(30));

            Assert.Equal(2, receivedJobs.Count);

            Assert.True(
                receivedJobs.ContainsKey(firstJob.Id));

            Assert.True(
                receivedJobs.ContainsKey(secondJob.Id));
        }
        finally
        {
            cancellation.Cancel();

            await Task.WhenAll(
                    firstConsumer,
                    secondConsumer)
                .WaitAsync(TimeSpan.FromSeconds(30));
        }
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