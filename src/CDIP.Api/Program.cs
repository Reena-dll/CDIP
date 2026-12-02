using CDIP.Infrastructure;
using CDIP.Application.Features.Imports.Create;
using Microsoft.AspNetCore.Http.Features;
using System.Text.Json.Serialization;
using CDIP.Infrastructure.Messaging;
using CDIP.Api.Middleware;
using Microsoft.EntityFrameworkCore;
using CDIP.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddScoped<CreateImportHandler>();


builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

builder.Services.AddProblemDetails();

// Allow additional space for multipart headers.
long maxRequestBodySize =
    checked(maxFileSizeBytes + 1024 * 1024);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize =
        maxRequestBodySize;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit =
        maxRequestBodySize;
});

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();



var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .WithMethods("GET", "POST")
            .WithHeaders("Content-Type", "X-Api-Key")
            .WithExposedHeaders(
                "Content-Disposition",
                "Location");
    });
});


var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnly"))
{
    app.Logger.LogInformation(
        "Applying database migrations.");

    await using var scope = app.Services.CreateAsyncScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<CDIPDbContext>();

    await dbContext.Database.MigrateAsync();

    app.Logger.LogInformation(
        "Database migrations completed successfully.");

    return;
}

app.UseExceptionHandler();

app.UseRouting();

app.UseCors("Frontend");

app.UseMiddleware<ApiKeyMiddleware>();

app.MapControllers();

app.Run();