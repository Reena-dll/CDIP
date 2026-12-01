using System.Text.Json;
using CDIP.Domain.Entities;
using CDIP.Infrastructure.Messaging;
using CDIP.Infrastructure.Persistence.Models;
using CDIP.Infrastructure.Persistence.Services;
using CDIP.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;
using Xunit;

namespace CDIP.Infrastructure.Tests.Messaging;

public sealed class OutboxDispatcherTests
    : IClassFixture<PostgreSqlFixture>
{
    private readonly PostgreSqlFixture _fixture;

    private readonly TestClock _clock = new();

    public OutboxDispatcherTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Dispatch_ShouldRetryAndPublishMessage()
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

        // Arrange

        var job = new ImportJob(
            processNumber: "IMP-20261201-000001",
            fileName: "customers.csv",
            fileSize: 100,
            fileHash: new string('a', 64),
            storageKey: "imports/customers.csv",
            createdAt: _clock.Now);

        await using (var db = _fixture.CreateDbContext())
        {
            var writer = new ImportJobWriter(db);

            await writer.CreateWithOutboxAsync(job);
        }

        // Verify that a locked message is skipped.

        await using (var db = _fixture.CreateDbContext())
        {
            await using var transaction =
                await db.Database.BeginTransactionAsync();

            await db.OutboxMessages
                .FromSqlRaw(
                    "SELECT * FROM outbox_messages FOR UPDATE")
                .ToListAsync();

            Assert.False(await DispatchAsync(publisher));

            await transaction.RollbackAsync();
        }

        // Simulate publish failure.

        Assert.True(
            await DispatchAsync(new FailingPublisher()));

        await using (var db = _fixture.CreateDbContext())
        {
            var message =
                await db.OutboxMessages.SingleAsync();

            Assert.Null(message.PublishedAt);
            Assert.Equal(1, message.RetryCount);
            Assert.NotNull(message.LastError);

            Assert.Equal(
                _clock.Now.AddSeconds(5),
                message.NextRetryAt);
        }

        // Retry time has not arrived yet.

        Assert.False(await DispatchAsync(publisher));

        // Advance time and publish to real RabbitMQ.

        _clock.Now = _clock.Now.AddSeconds(5);

        Assert.True(await DispatchAsync(publisher));

        await using (var db = _fixture.CreateDbContext())
        {
            var message =
                await db.OutboxMessages.SingleAsync();

            Assert.Equal(_clock.Now, message.PublishedAt);
            Assert.Null(message.NextRetryAt);
            Assert.Null(message.LastError);
            Assert.Equal(1, message.RetryCount);
        }

        // Verify actual RabbitMQ message.

        await using var connection =
            await factory.CreateConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        var delivery = await channel.BasicGetAsync(
            RabbitMqTopology.ImportQueue,
            autoAck: true);

        Assert.NotNull(delivery);

        using var payload = JsonDocument.Parse(delivery.Body);

        Assert.Equal(
            job.Id,
            payload.RootElement
                .GetProperty("importJobId")
                .GetGuid());

        // Published message must not be dispatched again.

        Assert.False(await DispatchAsync(publisher));

        Assert.Null(await channel.BasicGetAsync(
            RabbitMqTopology.ImportQueue,
            autoAck: true));
    }

    private async Task<bool> DispatchAsync(
        IOutboxPublisher publisher)
    {
        await using var db = _fixture.CreateDbContext();

        var dispatcher = new OutboxDispatcher(
            db,
            publisher,
            _clock,
            NullLogger<OutboxDispatcher>.Instance);

        return await dispatcher.DispatchNextAsync();
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } =
            new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FailingPublisher : IOutboxPublisher
    {
        public Task PublishAsync(
            OutboxMessage message,
            CancellationToken cancellationToken = default)
        {
            return Task.FromException(
                new IOException("Simulated publish failure."));
        }
    }
}