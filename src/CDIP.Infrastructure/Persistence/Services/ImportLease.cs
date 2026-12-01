using CDIP.Application.Features.Imports.Process;
using CDIP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CDIP.Infrastructure.Persistence.Services;

internal static class ImportLease
{
    private static readonly TimeSpan Duration =
        TimeSpan.FromMinutes(2);

    public static async Task<DateTimeOffset> GetDatabaseTimeAsync(
        CDIPDbContext db,
        CancellationToken token)
    {
        return await db.Database
            .SqlQueryRaw<DateTimeOffset>(
                """
                SELECT clock_timestamp() AS "Value"
                """)
            .SingleAsync(token);
    }

    public static async Task<ImportJob?> LockJobAsync(
        CDIPDbContext db,
        Guid importJobId,
        CancellationToken token)
    {
        var jobs = await db.ImportJobs
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM public.import_jobs
                WHERE id = {importJobId}
                FOR UPDATE
                """)
            .ToListAsync(token);

        return jobs.SingleOrDefault();
    }

    public static bool IsActive(
        CDIPDbContext db,
        ImportJob job,
        DateTimeOffset now)
    {
        var entry = db.Entry(job);

        var token = entry
            .Property<Guid?>("LeaseToken")
            .CurrentValue;

        var expiresAt = entry
            .Property<DateTimeOffset?>("LeaseExpiresAt")
            .CurrentValue;

        return token.HasValue &&
               expiresAt.HasValue &&
               expiresAt.Value > now;
    }

    public static void EnsureOwner(
        CDIPDbContext db,
        ImportJob job,
        Guid leaseToken,
        DateTimeOffset now)
    {
        var currentToken = db.Entry(job)
            .Property<Guid?>("LeaseToken")
            .CurrentValue;

        if (leaseToken == Guid.Empty ||
            currentToken != leaseToken ||
            !IsActive(db, job, now))
        {
            throw new ImportLeaseException(
                "Import processing lease is no longer valid.");
        }
    }

    public static void Assign(
        CDIPDbContext db,
        ImportJob job,
        Guid leaseToken,
        DateTimeOffset now)
    {
        var entry = db.Entry(job);

        entry.Property<Guid?>("LeaseToken")
            .CurrentValue = leaseToken;

        entry.Property<DateTimeOffset?>("LeaseExpiresAt")
            .CurrentValue = now.Add(Duration);
    }

    public static void Clear(
        CDIPDbContext db,
        ImportJob job)
    {
        var entry = db.Entry(job);

        entry.Property<Guid?>("LeaseToken")
            .CurrentValue = null;

        entry.Property<DateTimeOffset?>("LeaseExpiresAt")
            .CurrentValue = null;
    }

    public static DateTimeOffset GetDomainTime(
        ImportJob job,
        DateTimeOffset now)
    {
        return now < job.UpdatedAt
            ? job.UpdatedAt
            : now;
    }
}