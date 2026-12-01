using CDIP.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CDIP.Worker.Services;

public sealed class OutboxDispatchWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxDispatchWorker> _logger;

    public OutboxDispatchWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxDispatchWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Outbox dispatcher started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            bool processed = false;

            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var dispatcher = scope.ServiceProvider
                    .GetRequiredService<OutboxDispatcher>();

                processed = await dispatcher.DispatchNextAsync(
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Outbox dispatch operation failed.");

                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    stoppingToken);

                continue;
            }

            if (!processed)
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    stoppingToken);
            }
        }
    }
}