using CDIP.Application.Features.Imports.Process;
using CDIP.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CDIP.Worker.Services;

public sealed class ImportProcessingWorker : BackgroundService
{
    private readonly RabbitMqConsumer _consumer;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ImportProcessingWorker> _logger;

    private readonly int _consumerCount;

    public ImportProcessingWorker(
        RabbitMqConsumer consumer,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<ImportProcessingWorker> logger)
    {
        _consumer = consumer;
        _scopeFactory = scopeFactory;
        _logger = logger;

        _consumerCount = configuration.GetValue<int>(
            "ImportProcessing:ConsumerCount", 1);

        if (_consumerCount is < 1 or > 8)
        {
            throw new InvalidOperationException(
                "Consumer count must be between 1 and 8.");
        }
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Starting {ConsumerCount} import consumers.",
            _consumerCount);

        var consumers = Enumerable
            .Range(1, _consumerCount)
            .Select(number => RunConsumerAsync(
                number,
                stoppingToken))
            .ToArray();

        await Task.WhenAll(consumers);
    }

    private async Task RunConsumerAsync(
        int consumerNumber,
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation(
                    "Starting import consumer {ConsumerNumber}.",
                    consumerNumber);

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
                    "Import consumer {ConsumerNumber} failed.",
                    consumerNumber);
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