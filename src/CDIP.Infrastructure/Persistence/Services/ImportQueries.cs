using System.Globalization;
using System.Text;
using System.Text.Json;
using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Features.Imports.Read;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ImportQueries : IImportQueries
{
    private readonly CDIPDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public ImportQueries(
        CDIPDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<ImportJobDto>> GetPageAsync(
        int page,
        int pageSize,
        ImportJobStatus? status,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(page, pageSize);

        var query = _dbContext.ImportJobs
            .AsNoTracking();

        if (status.HasValue)
        {
            query = query.Where(
                x => x.Status == status.Value);
        }

        long totalCount = await query.LongCountAsync(
            cancellationToken);

        var jobs = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ImportJobDto>(
            jobs.Select(MapJob).ToArray(),
            page,
            pageSize,
            totalCount);
    }

    public async Task<ImportJobDto?> GetByIdAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default)
    {
        var job = await _dbContext.ImportJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == importJobId,
                cancellationToken);

        return job is null
            ? null
            : MapJob(job);
    }

    public async Task<PagedResult<ImportErrorDto>?> GetErrorsAsync(
        Guid importJobId,
        int page,
        int pageSize,
        ImportErrorType? errorType,
        CancellationToken cancellationToken = default)
    {
        ValidatePagination(page, pageSize);

        bool exists = await _dbContext.ImportJobs
            .AnyAsync(
                x => x.Id == importJobId,
                cancellationToken);

        if (!exists)
        {
            return null;
        }

        var query = _dbContext.ImportErrors
            .AsNoTracking()
            .Where(x => x.ImportJobId == importJobId);

        if (errorType.HasValue)
        {
            query = query.Where(
                x => x.ErrorType == errorType.Value);
        }

        long totalCount = await query.LongCountAsync(
            cancellationToken);

        var errors = await query
            .OrderBy(x => x.RowNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ImportErrorDto>(
            errors.Select(MapError).ToArray(),
            page,
            pageSize,
            totalCount);
    }

    public async Task<ImportSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        var groups = await _dbContext.ImportJobs
            .AsNoTracking()
            .GroupBy(x => x.Status)
            .Select(group => new
            {
                Status = group.Key,
                Count = group.LongCount(),

                Processed = group.Sum(
                    x => (long)x.ProcessedRows),

                Successful = group.Sum(
                    x => (long)x.SuccessfulRows),

                Failed = group.Sum(
                    x => (long)x.FailedRows),

                Duplicate = group.Sum(
                    x => (long)x.DuplicateRows)
            })
            .ToListAsync(cancellationToken);

        long CountByStatus(ImportJobStatus status)
        {
            return groups
                .Where(x => x.Status == status)
                .Sum(x => x.Count);
        }

        return new ImportSummaryDto(
            TotalImports: groups.Sum(x => x.Count),

            PendingImports:
                CountByStatus(ImportJobStatus.Pending),

            ProcessingImports:
                CountByStatus(ImportJobStatus.Processing),

            CompletedImports:
                CountByStatus(ImportJobStatus.Completed),

            PartiallyCompletedImports:
                CountByStatus(ImportJobStatus.PartiallyCompleted),

            FailedImports:
                CountByStatus(ImportJobStatus.Failed),

            ProcessedRows:
                groups.Sum(x => x.Processed),

            SuccessfulRows:
                groups.Sum(x => x.Successful),

            FailedRows:
                groups.Sum(x => x.Failed),

            DuplicateRows:
                groups.Sum(x => x.Duplicate));
    }

    public async Task ExportErrorsAsync(
        Guid importJobId,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        await using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(true),
            bufferSize: 64 * 1024,
            leaveOpen: true);

        const string header =
            "Row Number,Customer ID,Error Type," +
            "Error Codes,Error Messages,Invalid Fields," +
            "Original Row Data,Details";

        await writer.WriteLineAsync(
            header.AsMemory(),
            cancellationToken);

        var query = _dbContext.ImportErrors
            .AsNoTracking()
            .Where(x => x.ImportJobId == importJobId)
            .OrderBy(x => x.RowNumber)
            .AsAsyncEnumerable();

        await foreach (var error in query
            .WithCancellation(cancellationToken))
        {
            string line = string.Join(",",
                error.RowNumber.ToString(
                    CultureInfo.InvariantCulture),

                EscapeCsv(error.CustomerId),

                EscapeCsv(error.ErrorType.ToString()),

                EscapeCsv(string.Join(" | ",
                    error.Details.Select(x => x.ErrorCode))),

                EscapeCsv(string.Join(" | ",
                    error.Details.Select(x => x.ErrorMessage))),

                EscapeCsv(string.Join(" | ",
                    error.Details.Select(x => x.InvalidField))),

                EscapeCsv(error.OriginalRowData),

                EscapeCsv(JsonSerializer.Serialize(
                    error.Details,
                    JsonOptions)));

            await writer.WriteLineAsync(
                line.AsMemory(),
                cancellationToken);
        }

        await writer.FlushAsync(cancellationToken);
    }

    private ImportJobDto MapJob(ImportJob job)
    {
        double? durationSeconds = null;

        if (job.StartedAt.HasValue)
        {
            var endTime = job.CompletedAt
                ?? _timeProvider.GetUtcNow();

            durationSeconds = Math.Round(
                Math.Max(0,
                    (endTime - job.StartedAt.Value)
                        .TotalSeconds),
                3);
        }

        return new ImportJobDto(
            job.Id,
            job.ProcessNumber,
            job.FileName,
            job.FileSize,
            job.Status,
            job.TotalRows,
            job.ProcessedRows,
            job.SuccessfulRows,
            job.FailedRows,
            job.DuplicateRows,
            job.ProgressPercentage,
            job.FailureReason,
            job.CreatedAt,
            job.UpdatedAt,
            job.StartedAt,
            job.CompletedAt,
            durationSeconds);
    }

    private static ImportErrorDto MapError(
        ImportError error)
    {
        return new ImportErrorDto(
            error.Id,
            error.RowNumber,
            error.CustomerId,
            error.ErrorType,
            error.OriginalRowData,

            error.Details.Select(x =>
                new ImportErrorDetailDto(
                    x.ErrorCode,
                    x.ErrorMessage,
                    x.InvalidField))
                .ToArray(),

            error.CreatedAt);
    }

    private static string EscapeCsv(string? value)
    {
        value ??= string.Empty;

        string trimmed = value.TrimStart();

        // Mitigate spreadsheet formula injection.
        if ((value.Length > 0 &&
             char.IsControl(value[0])) ||

            (trimmed.Length > 0 &&
             "=+-@＝＋－＠".Contains(trimmed[0])))
        {
            value = "'" + value;
        }

        return "\"" +
            value.Replace("\"", "\"\"") +
            "\"";
    }

    private static void ValidatePagination(
        int page,
        int pageSize)
    {
        if (page is < 1 or > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(page));
        }

        if (pageSize is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize));
        }
    }
}


 #region 

 /* 
 Teknik	Neden?
AsNoTracking()	Salt okunur sorgularda ChangeTracker maliyetini azaltmak
Skip() / Take()	Veritabanı seviyesinde pagination
GroupBy() / Sum()	İstatistikleri PostgreSQL üzerinde hesaplamak
OrderBy()	Tutarlı sayfalama sırası
AsAsyncEnumerable()	Büyük hata raporlarını streaming olarak aktarmak
EscapeCsv()	CSV formatını korumak ve formül enjeksiyonu riskini azaltmak
CancellationToken	Kullanıcı bağlantıyı keserse işlemi iptal edebilmek
 
 */
 #endregion