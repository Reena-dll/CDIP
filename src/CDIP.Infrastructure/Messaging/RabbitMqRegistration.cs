using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace CDIP.Infrastructure.Messaging;

public static class RabbitMqRegistration
{
    public static IServiceCollection AddRabbitMq(
        this IServiceCollection services,
        string host,
        int port,
        string virtualHost,
        string username,
        string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        ArgumentException.ThrowIfNullOrWhiteSpace(virtualHost);

        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(port);

        services.AddSingleton(new ConnectionFactory
        {
            HostName = host,
            Port = port,
            VirtualHost = virtualHost,
            UserName = username,
            Password = password,

            ClientProvidedName = "CDIP.OutboxPublisher",

            AutomaticRecoveryEnabled = false,

            RequestedHeartbeat = TimeSpan.FromSeconds(30),

            RequestedConnectionTimeout =
                TimeSpan.FromSeconds(10)
        });

        services.AddSingleton<IOutboxPublisher, RabbitMqPublisher>();
        services.AddScoped<OutboxDispatcher>();
        services.AddSingleton<RabbitMqConsumer>();
        
        return services;
    }
}