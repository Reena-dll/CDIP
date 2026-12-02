using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Features.Imports.Process;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ImportJobProcessingStore
    : IImportJobProcessingStore
{
    private readonly IDbContextFactory<CDIPDbContext> _dbFactory;
    private readonly ILogger<ImportJobProcessingStore> _logger;

    private const int MaxAttempts = 5;
    
    public ImportJobProcessingStore(
        IDbContextFactory<CDIPDbContext> dbFactory,
        ILogger<ImportJobProcessingStore> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<ImportProcessingState?> AcquireAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(
                cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        var job = await ImportLease.LockJobAsync(
            db, importJobId, cancellationToken);

        if (job is null)
        {
            _logger.LogWarning(
                "Import job not found. ImportJobId: {ImportJobId}",
                importJobId);

            return null;
        }

        if (job.Status is ImportJobStatus.Completed
            or ImportJobStatus.PartiallyCompleted
            or ImportJobStatus.Failed)
        {
            return null;
        }

        var now = await ImportLease.GetDatabaseTimeAsync(
            db, cancellationToken);

        if (ImportLease.IsActive(db, job, now))
        {
            throw new ImportLeaseException(
                "Import job is owned by another worker.");
        }

        if (job.Status == ImportJobStatus.Pending)
        {
            job.Start(
                ImportLease.GetDomainTime(job, now));
        }

        if (job.Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                "Import job cannot be processed.");
        }

        var leaseToken = Guid.CreateVersion7();

        ImportLease.Assign(
            db, job, leaseToken, now);

        int? lastBatchNumber = await db.ImportBatches
            .Where(x => x.ImportJobId == importJobId)
            .Select(x => (int?)x.BatchNumber)
            .MaxAsync(cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new ImportProcessingState(
            LeaseToken: leaseToken,
            StorageKey: job.StorageKey,
            FileHash: job.FileHash,
            TotalRows: job.TotalRows,
            ProcessedRows: job.ProcessedRows,
            NextBatchNumber: (lastBatchNumber ?? 0) + 1,
            ValidationTime: job.CreatedAt);
    }

    public Task RenewAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default)
    {
        return UpdateAsync(
            importJobId,
            leaseToken,
            (_, _) => { },
            clearLease: false,
            cancellationToken);
    }

    public Task SetTotalRowsAsync(
        Guid importJobId,
        Guid leaseToken,
        int totalRows,
        CancellationToken cancellationToken = default)
    {
        return UpdateAsync(
            importJobId,
            leaseToken,
            (job, now) => job.SetTotalRows(totalRows, now),
            clearLease: false,
            cancellationToken);
    }

    public Task CompleteAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default)
    {
        return UpdateAsync(
            importJobId,
            leaseToken,
            (job, now) => job.Complete(now),
            clearLease: true,
            cancellationToken);
    }

    public Task FailAsync(
        Guid importJobId,
        Guid leaseToken,
        string reason,
        CancellationToken cancellationToken = default)
    {
        return UpdateAsync(
            importJobId,
            leaseToken,
            (job, now) => job.Fail(reason, now),
            clearLease: true,
            cancellationToken);
    }

    public async Task ReleaseAsync(
        Guid importJobId,
        Guid leaseToken,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(
                cancellationToken);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE public.import_jobs
            SET lease_token = NULL,
                lease_expires_at = NULL
            WHERE id = {importJobId}
              AND lease_token = {leaseToken}
            """,
            cancellationToken);
    }

    private async Task UpdateAsync(
        Guid importJobId,
        Guid leaseToken,
        Action<ImportJob, DateTimeOffset> action,
        bool clearLease,
        CancellationToken token)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(token);

        await using var transaction =
            await db.Database.BeginTransactionAsync(token);

        var job = await ImportLease.LockJobAsync(
            db, importJobId, token)
            ?? throw new InvalidOperationException(
                "Import job was not found.");

        var now = await ImportLease.GetDatabaseTimeAsync(
            db, token);

        ImportLease.EnsureOwner(
            db, job, leaseToken, now);

        action(
            job,
            ImportLease.GetDomainTime(job, now));

        if (clearLease)
        {
            ImportLease.Clear(db, job);
        }
        else
        {
            ImportLease.Assign(
                db, job, leaseToken, now);
        }

        await db.SaveChangesAsync(token);

        await transaction.CommitAsync(token);
    }


    public async Task<bool> RegisterFailureAsync(
    Guid importJobId,
    Guid leaseToken,
    string error,
    CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(
                cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        var job = await ImportLease.LockJobAsync(
            db,
            importJobId,
            cancellationToken)
            ?? throw new InvalidOperationException(
                "Import job was not found.");

        var now = await ImportLease.GetDatabaseTimeAsync(
            db,
            cancellationToken);

        ImportLease.EnsureOwner(
            db,
            job,
            leaseToken,
            now);

        var entry = db.Entry(job);

        var retryProperty =
            entry.Property<int>("RetryCount");

        int retryCount = Math.Min(
            retryProperty.CurrentValue + 1,
            MaxAttempts);

        retryProperty.CurrentValue = retryCount;

        entry.Property<string?>("LastProcessingError")
            .CurrentValue = error.Length > 200
                ? error[..200]
                : error;

        bool exhausted = retryCount >= MaxAttempts;

        if (exhausted)
        {
            job.Fail(
                "Maximum processing attempts exceeded.",
                ImportLease.GetDomainTime(job, now));

            ImportLease.Clear(db, job);
        }
        else
        {
            ImportLease.Assign(
                db,
                job,
                leaseToken,
                now);
        }

        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogWarning(
            "Import processing failure. JobId: {JobId}, " +
            "Attempt: {Attempt}/{MaxAttempts}, Error: {Error}",
            importJobId,
            retryCount,
            MaxAttempts,
            error);

        return exhausted;
    }
}