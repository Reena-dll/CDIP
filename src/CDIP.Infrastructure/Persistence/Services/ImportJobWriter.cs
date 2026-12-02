using CDIP.Application.Abstractions.Persistence;
using CDIP.Domain.Entities;
using CDIP.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ImportJobWriter : IImportJobWriter
{
    private readonly CDIPDbContext _dbContext;

    public ImportJobWriter(CDIPDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ImportJob> CreateWithOutboxAsync(
        ImportJob importJob,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(importJob);

        var existingJob = await FindByHashAsync(
            importJob.FileHash,
            cancellationToken);

        if (existingJob is not null)
        {
            return existingJob;
        }

        var outboxMessage =
            OutboxMessage.CreateImportRequested(importJob);

        _dbContext.ImportJobs.Add(importJob);
        _dbContext.OutboxMessages.Add(outboxMessage);

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            return importJob;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "uq_import_jobs_file_hash"
            })
        {
            // Another request inserted the same file concurrently.

            _dbContext.Entry(importJob).State =
                EntityState.Detached;

            _dbContext.Entry(outboxMessage).State =
                EntityState.Detached;

            return await FindByHashAsync(
                importJob.FileHash,
                cancellationToken)
                ?? throw new InvalidOperationException(
                    "Existing import job could not be found.",
                    exception);
        }
    }

    private Task<ImportJob?> FindByHashAsync(
        string fileHash,
        CancellationToken cancellationToken)
    {
        return _dbContext.ImportJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.FileHash == fileHash,
                cancellationToken);
    }
}