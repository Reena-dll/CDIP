using System.Text;
using CDIP.Infrastructure.Persistence.Models;
using RabbitMQ.Client;

namespace CDIP.Infrastructure.Messaging;

public sealed class RabbitMqPublisher
    : IOutboxPublisher, IAsyncDisposable
{
    private readonly ConnectionFactory _connectionFactory;

    private readonly SemaphoreSlim _publishLock = new(1, 1);

    private IConnection? _connection;

    public RabbitMqPublisher(
        ConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task PublishAsync(
        OutboxMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.MessageType !=
            OutboxMessage.ImportRequestedMessageType)
        {
            throw new InvalidOperationException(
                "Unsupported outbox message type.");
        }

        await _publishLock.WaitAsync(cancellationToken);

        try
        {
            using var timeout =
                CancellationTokenSource
                    .CreateLinkedTokenSource(cancellationToken);

            timeout.CancelAfter(TimeSpan.FromSeconds(15));

            var token = timeout.Token;

            var connection = await GetConnectionAsync(token);

            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            await using var channel =
                await connection.CreateChannelAsync(
                    channelOptions,
                    token);

            await channel.QueueDeclareAsync(
                queue: RabbitMqTopology.ImportQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: token);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                Persistent = true,
                MessageId = message.Id.ToString(),
                Type = message.MessageType
            };

            byte[] body = Encoding.UTF8.GetBytes(
                message.Payload);

            await channel.BasicPublishAsync(
                exchange: RabbitMqTopology.Exchange,
                routingKey: RabbitMqTopology.RoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: token);
        }
        finally
        {
            _publishLock.Release();
        }
    }

    private async Task<IConnection> GetConnectionAsync(
        CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();

            _connection = null;
        }

        _connection =
            await _connectionFactory.CreateConnectionAsync(
                cancellationToken: cancellationToken);

        return _connection;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }
        }
        finally
        {
            _publishLock.Dispose();
        }
    }
}

#region Note

/* 

Kavram	Neden kullandık?
IConnection	RabbitMQ ile TCP bağlantısı
IChannel	Bağlantı üzerinden mesajlaşma kanalı
Durable	RabbitMQ yeniden başladığında kuyruk korunsun
Persistent	Mesaj kalıcı olarak saklanabilsin
Mandatory	Yönlendirilemeyen mesajı tespit edelim
Publisher Confirm	RabbitMQ'nun mesajı kabul ettiğini doğrulayalım
MessageId	Outbox mesajının benzersiz kimliğini taşıyalım
SemaphoreSlim	Publisher erişimini sıralı ve güvenli yönetelim
Timeout	Yayınlama girişimi süresiz beklemesin
*/

#endregion