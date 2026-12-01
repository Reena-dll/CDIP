using CDIP.Infrastructure;
using CDIP.Infrastructure.Messaging;
using CDIP.Worker.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using CDIP.Application.Features.Imports.Process;

var builder = Host.CreateApplicationBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("CDIP")
    ?? throw new InvalidOperationException(
        "CDIP connection string is not configured.");

var configuredStorageRoot =
    builder.Configuration["FileStorage:RootPath"]
    ?? throw new InvalidOperationException(
        "File storage root path is not configured.");

var storageRoot = Path.GetFullPath(
    configuredStorageRoot,
    builder.Environment.ContentRootPath);

var maxFileSizeBytes =
    builder.Configuration.GetValue<long>(
        "FileStorage:MaxFileSizeBytes");

builder.Services.AddInfrastructure(
    connectionString,
    storageRoot,
    maxFileSizeBytes);

var rabbitMqSection =
    builder.Configuration.GetSection("RabbitMQ");

builder.Services.AddRabbitMq(
    host: rabbitMqSection["Host"]
        ?? throw new InvalidOperationException(
            "RabbitMQ host is not configured."),

    port: rabbitMqSection.GetValue<int>("Port"),

    virtualHost: rabbitMqSection["VirtualHost"]
        ?? throw new InvalidOperationException(
            "RabbitMQ virtual host is not configured."),

    username: rabbitMqSection["Username"]
        ?? throw new InvalidOperationException(
            "RabbitMQ username is not configured."),

    password: rabbitMqSection["Password"]
        ?? throw new InvalidOperationException(
            "RabbitMQ password is not configured."));

builder.Services.AddHostedService<OutboxDispatchWorker>();
builder.Services.AddHostedService<ImportProcessingWorker>();
builder.Services.AddSingleton<CustomerRowValidator>();
builder.Services.AddScoped<
    IImportProcessingHandler,
    ImportProcessingHandler>();

var host = builder.Build();

await host.RunAsync();