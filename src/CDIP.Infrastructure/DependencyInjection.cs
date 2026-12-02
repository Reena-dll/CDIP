using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Abstractions.Storage;
using CDIP.Infrastructure.Persistence;
using CDIP.Infrastructure.Persistence.Services;
using CDIP.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CDIP.Application.Abstractions.Csv;
using CDIP.Infrastructure.Csv;

namespace CDIP.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string storageRoot,
        long maxFileSizeBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            connectionString);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            storageRoot);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maxFileSizeBytes);

        services.AddDbContextFactory<CDIPDbContext>(options =>
            {
                options.UseNpgsql(connectionString);
            });
        services.AddScoped<
            IProcessNumberGenerator,
            ProcessNumberGenerator>();

        services.AddScoped<
            IImportJobWriter,
            ImportJobWriter>();

        services.AddSingleton<IFileStorage>(_ =>
            new LocalFileStorage(
                storageRoot,
                maxFileSizeBytes));

        services.AddSingleton<TimeProvider>(
            TimeProvider.System);

        services.AddSingleton<
            ICsvCustomerReader,
            CsvCustomerReader>();


        services.AddScoped<
            IImportBatchWriter,
            ImportBatchWriter>();

        services.AddScoped<
            IImportJobProcessingStore,
            ImportJobProcessingStore>();
            
        services.AddScoped<IImportQueries, ImportQueries>();

        
        return services;
    }
}