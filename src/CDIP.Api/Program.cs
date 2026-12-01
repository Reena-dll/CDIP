using CDIP.Infrastructure;
using CDIP.Application.Features.Imports.Create;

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

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
