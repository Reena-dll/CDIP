using CDIP.Application.Features.Imports.Process;
using CDIP.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CDIP.Worker.Services;

public sealed class ImportProcessingWorker : BackgroundService
{
    private readonly RabbitMqConsumer _consumer;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ImportProcessingWorker> _logger;

    public ImportProcessingWorker(
        RabbitMqConsumer consumer,
        IServiceScopeFactory scopeFactory,
        ILogger<ImportProcessingWorker> logger)
    {
        _consumer = consumer;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _consumer.ConsumeAsync(
                    ProcessImportAsync,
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
                    "Import consumer connection failed.");
            }

            if (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(5),
                    stoppingToken);
            }
        }
    }

    private async Task ProcessImportAsync(
        Guid importJobId,
        CancellationToken cancellationToken)
    {
        await using var scope =
            _scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider
            .GetRequiredService<IImportProcessingHandler>();

        await handler.HandleAsync(
            importJobId,
            cancellationToken);
    }
}