using System.Data;
using System.Text.Json;
using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Features.Imports.Process;
using CDIP.Domain.Entities;
using CDIP.Domain.Enums;
using CDIP.Domain.ValueObjects;
using CDIP.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ImportBatchWriter : IImportBatchWriter //COPY, staging, duplicate kontrolü, hata kayıtları, checkpoint ve transaction yönetimi burada birleşecek.
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly IDbContextFactory<CDIPDbContext> _dbFactory;
    private readonly TimeProvider _timeProvider;

    public ImportBatchWriter(
        IDbContextFactory<CDIPDbContext> dbFactory,
        TimeProvider timeProvider)
    {
        _dbFactory = dbFactory;
        _timeProvider = timeProvider;
    }

    public async Task<BatchWriteResult> WriteAsync(
        Guid importJobId,
        Guid leaseToken,
        int batchNumber,
        IReadOnlyList<ImportBatchRow> rows,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            batchNumber);

        if (rows.Count == 0 ||
            rows.Count > IImportBatchWriter.BatchSize)
        {
            throw new ArgumentException(
                "Invalid batch size.",
                nameof(rows));
        }

        int startRow = rows[0].Row.RowNumber;
        int endRow = rows[^1].Row.RowNumber;

        if (startRow <= 0)
        {
            throw new ArgumentException(
                "Invalid starting row number.");
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Row.RowNumber != startRow + i)
            {
                throw new ArgumentException(
                    "Batch rows must be sequential.");
            }
        }

        await using var db =
            await _dbFactory.CreateDbContextAsync(
                cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // 1. Lock import job.

        var jobs = await db.ImportJobs
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM public.import_jobs
                WHERE id = {importJobId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        var job = jobs.SingleOrDefault()
            ?? throw new InvalidOperationException(
                "Import job was not found.");

        var leaseTime = await ImportLease.GetDatabaseTimeAsync(db, cancellationToken);
            ImportLease.EnsureOwner(
                db,
                job,
                leaseToken,
                leaseTime);

        // 2. Check whether the batch was already committed.

        var existingBatch = await db.ImportBatches
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.ImportJobId == importJobId &&
                     x.BatchNumber == batchNumber,
                cancellationToken);

        if (existingBatch is not null)
        {
            if (existingBatch.StartRowNumber != startRow ||
                existingBatch.EndRowNumber != endRow)
            {
                throw new InvalidOperationException(
                    "Committed batch range does not match.");
            }

            await transaction.CommitAsync(cancellationToken);

            return new BatchWriteResult(
                existingBatch.SuccessfulRows,
                existingBatch.FailedRows,
                existingBatch.DuplicateRows,
                AlreadyCommitted: true);
        }

        if (job.Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                "Import job is not processing.");
        }

        if (job.TotalRows is not int totalRows ||
            endRow > totalRows ||
            job.ProcessedRows != startRow - 1)
        {
            throw new InvalidOperationException(
                "Batch does not match the import checkpoint.");
        }

        int? lastBatchNumber = await db.ImportBatches
            .Where(x => x.ImportJobId == importJobId)
            .Select(x => (int?)x.BatchNumber)
            .MaxAsync(cancellationToken);

        if (batchNumber != (lastBatchNumber ?? 0) + 1)
        {
            throw new InvalidOperationException(
                "Invalid batch sequence.");
        }

        var connection =
            (NpgsqlConnection)db.Database.GetDbConnection();

        var npgsqlTransaction =
            (NpgsqlTransaction)transaction.GetDbTransaction();

        // 3. Separate valid and invalid rows.

        var candidates = rows
            .Where(x => x.Validation.IsValid)
            .ToList();

        var invalidRows = rows
            .Where(x => !x.Validation.IsValid)
            .ToList();

        var insertedIds = new HashSet<Guid>();

        var duplicateDetails =
            new Dictionary<int, List<ImportErrorDetail>>();

        if (candidates.Count > 0)
        {
            // 4. Create temporary staging table.

            await CreateStagingTableAsync(
                connection,
                npgsqlTransaction,
                cancellationToken);

            // 5. Bulk copy valid customer candidates.

            await CopyCustomersAsync(
                connection,
                candidates,
                cancellationToken);

            // 6. Insert non-duplicate customers.

            insertedIds = await InsertCustomersAsync(
                connection,
                npgsqlTransaction,
                cancellationToken);

            // 7. Identify duplicate rows.

            duplicateDetails = await ReadDuplicateDetailsAsync(
                connection,
                npgsqlTransaction,
                candidates,
                insertedIds,
                cancellationToken);
        }

        // 8. Create import errors.

        var now = ImportLease.GetDomainTime(
            job,
            _timeProvider.GetUtcNow());

        var errors = new List<ImportError>();

        foreach (var row in invalidRows)
        {
            errors.Add(new ImportError(
                importJobId: importJobId,
                rowNumber: row.Row.RowNumber,
                customerId: row.Row.CustomerId,
                errorType: ImportErrorType.Validation,
                originalRowData: row.Row.OriginalRowData,
                details: row.Validation.Errors,
                createdAt: now));
        }

        foreach (var row in candidates)
        {
            if (insertedIds.Contains(
                row.Validation.Customer!.Id))
            {
                continue;
            }

            errors.Add(new ImportError(
                importJobId: importJobId,
                rowNumber: row.Row.RowNumber,
                customerId: row.Row.CustomerId,
                errorType: ImportErrorType.Duplicate,
                originalRowData: row.Row.OriginalRowData,
                details: duplicateDetails[row.Row.RowNumber],
                createdAt: now));
        }

        // 9. Bulk copy import errors.

        if (errors.Count > 0)
        {
            await CopyErrorsAsync(
                connection,
                errors,
                cancellationToken);
        }

        // 10. Update import counters and checkpoint.

        var result = new BatchWriteResult(
            SuccessfulRows: insertedIds.Count,
            FailedRows: invalidRows.Count,
            DuplicateRows:
                candidates.Count - insertedIds.Count);

        job.RegisterBatchResult(
            result.SuccessfulRows,
            result.FailedRows,
            result.DuplicateRows,
            now);

        db.ImportBatches.Add(new ImportBatch
        {
            Id = Guid.CreateVersion7(),
            ImportJobId = importJobId,
            BatchNumber = batchNumber,
            StartRowNumber = startRow,
            EndRowNumber = endRow,
            TotalRows = rows.Count,
            SuccessfulRows = result.SuccessfulRows,
            FailedRows = result.FailedRows,
            DuplicateRows = result.DuplicateRows,
            CompletedAt = now
        });

        var renewedAt = await ImportLease.GetDatabaseTimeAsync(db, cancellationToken);          
            ImportLease.Assign(
                db,
                job,
                leaseToken,
                renewedAt);

        await db.SaveChangesAsync(cancellationToken);

        // 11. Commit all changes atomically.

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private static async Task CreateStagingTableAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken token)
    {
        const string sql =
            """
            CREATE TEMP TABLE staging_customers
            (
                LIKE public.customers,
                row_number integer NOT NULL
            )
            ON COMMIT DROP
            """;

        await using var command =
            new NpgsqlCommand(sql, connection, transaction);

        await command.ExecuteNonQueryAsync(token);
    }

    private static async Task CopyCustomersAsync(
        NpgsqlConnection connection,
        IReadOnlyList<ImportBatchRow> rows,
        CancellationToken token)
    {
        const string sql =
            """
            COPY pg_temp.staging_customers
            (
                id,
                row_number,
                customer_id,
                first_name,
                last_name,
                national_id,
                email,
                phone,
                birth_date,
                created_date
            )
            FROM STDIN (FORMAT BINARY)
            """;

        await using var writer =
            await connection.BeginBinaryImportAsync(
                sql, token);

        foreach (var row in rows)
        {
            var customer = row.Validation.Customer!;

            await writer.StartRowAsync(token);

            await writer.WriteAsync(
                customer.Id, NpgsqlDbType.Uuid, token);

            await writer.WriteAsync(
                row.Row.RowNumber,
                NpgsqlDbType.Integer, token);

            await writer.WriteAsync(
                customer.CustomerId,
                NpgsqlDbType.Varchar, token);

            await writer.WriteAsync(
                customer.FirstName,
                NpgsqlDbType.Varchar, token);

            await writer.WriteAsync(
                customer.LastName,
                NpgsqlDbType.Varchar, token);

            await writer.WriteAsync(
                customer.NationalId.Value,
                NpgsqlDbType.Varchar, token);

            await writer.WriteAsync(
                customer.Email.Value,
                NpgsqlDbType.Varchar, token);

            if (customer.Phone is null)
            {
                await writer.WriteNullAsync(token);
            }
            else
            {
                await writer.WriteAsync(
                    customer.Phone.Value,
                    NpgsqlDbType.Varchar, token);
            }

            if (customer.BirthDate is DateOnly birthDate)
            {
                await writer.WriteAsync(
                    birthDate,
                    NpgsqlDbType.Date, token);
            }
            else
            {
                await writer.WriteNullAsync(token);
            }

            await writer.WriteAsync(
                customer.CreatedDate,
                NpgsqlDbType.TimestampTz, token);
        }

        await writer.CompleteAsync(token);
    }

    private static async Task<HashSet<Guid>>
        InsertCustomersAsync(
            NpgsqlConnection connection,
            NpgsqlTransaction transaction,
            CancellationToken token)
    {
        const string sql =
            """
            INSERT INTO public.customers
            (
                id,
                customer_id,
                first_name,
                last_name,
                national_id,
                email,
                phone,
                birth_date,
                created_date
            )
            SELECT
                id,
                customer_id,
                first_name,
                last_name,
                national_id,
                email,
                phone,
                birth_date,
                created_date
            FROM pg_temp.staging_customers
            ORDER BY row_number
            ON CONFLICT DO NOTHING
            RETURNING id
            """;

        await using var command =
            new NpgsqlCommand(sql, connection, transaction);

        await using var reader =
            await command.ExecuteReaderAsync(token);

        var insertedIds = new HashSet<Guid>();

        while (await reader.ReadAsync(token))
        {
            insertedIds.Add(reader.GetGuid(0));
        }

        return insertedIds;
    }

    private static async Task<
        Dictionary<int, List<ImportErrorDetail>>>
        ReadDuplicateDetailsAsync(
            NpgsqlConnection connection,
            NpgsqlTransaction transaction,
            IReadOnlyList<ImportBatchRow> candidates,
            HashSet<Guid> insertedIds,
            CancellationToken token)
    {
        var result =
            new Dictionary<int, List<ImportErrorDetail>>();

        var rejectedIds = candidates
            .Select(x => x.Validation.Customer!.Id)
            .Where(id => !insertedIds.Contains(id))
            .ToArray();

        if (rejectedIds.Length == 0)
        {
            return result;
        }

        var insertedRowNumbers = candidates
            .Where(x => insertedIds.Contains(
                x.Validation.Customer!.Id))
            .ToDictionary(
                x => x.Validation.Customer!.Id,
                x => x.Row.RowNumber);

        const string sql =
            """
            SELECT
                s.row_number,
                c1.id,
                c2.id,
                c3.id
            FROM pg_temp.staging_customers s
            LEFT JOIN public.customers c1
                ON c1.customer_id = s.customer_id
            LEFT JOIN public.customers c2
                ON c2.national_id = s.national_id
            LEFT JOIN public.customers c3
                ON c3.email = s.email
            WHERE s.id = ANY(@rejected_ids)
            """;

        await using var command =
            new NpgsqlCommand(sql, connection, transaction);

        command.Parameters.AddWithValue(
            "rejected_ids",
            NpgsqlDbType.Array | NpgsqlDbType.Uuid,
            rejectedIds);

        await using var reader =
            await command.ExecuteReaderAsync(token);

        while (await reader.ReadAsync(token))
        {
            int rowNumber = reader.GetInt32(0);

            var details = new List<ImportErrorDetail>();

            AddConflict(
                reader, 1, rowNumber, insertedRowNumbers,
                details, "DUPLICATE_CUSTOMER_ID",
                "Customer ID");

            AddConflict(
                reader, 2, rowNumber, insertedRowNumbers,
                details, "DUPLICATE_NATIONAL_ID",
                "National ID");

            AddConflict(
                reader, 3, rowNumber, insertedRowNumbers,
                details, "DUPLICATE_EMAIL",
                "Email");

            if (details.Count == 0)
            {
                throw new InvalidOperationException(
                    "Unexpected customer insertion conflict.");
            }

            result.Add(rowNumber, details);
        }

        return result;
    }

    private static void AddConflict(
        NpgsqlDataReader reader,
        int column,
        int rowNumber,
        IReadOnlyDictionary<Guid, int> insertedRowNumbers,
        ICollection<ImportErrorDetail> details,
        string errorCode,
        string fieldName)
    {
        if (reader.IsDBNull(column))
        {
            return;
        }

        Guid conflictingId = reader.GetGuid(column);

        // A later row in the same batch must not be
        // reported as the cause of an earlier conflict.
        if (insertedRowNumbers.TryGetValue(
                conflictingId,
                out int insertedRowNumber) &&
            insertedRowNumber > rowNumber)
        {
            return;
        }

        details.Add(new ImportErrorDetail(
            errorCode,
            $"{fieldName} already exists.",
            fieldName));
    }

    private static async Task CopyErrorsAsync(
        NpgsqlConnection connection,
        IReadOnlyList<ImportError> errors,
        CancellationToken token)
    {
        const string sql =
            """
            COPY public.import_errors
            (
                id,
                import_job_id,
                row_number,
                customer_id,
                error_type,
                original_row_data,
                details,
                created_at
            )
            FROM STDIN (FORMAT BINARY)
            """;

        await using var writer =
            await connection.BeginBinaryImportAsync(
                sql, token);

        foreach (var error in errors)
        {
            await writer.StartRowAsync(token);

            await writer.WriteAsync(
                error.Id, NpgsqlDbType.Uuid, token);

            await writer.WriteAsync(
                error.ImportJobId,
                NpgsqlDbType.Uuid, token);

            await writer.WriteAsync(
                error.RowNumber,
                NpgsqlDbType.Integer, token);

            if (error.CustomerId is null)
            {
                await writer.WriteNullAsync(token);
            }
            else
            {
                await writer.WriteAsync(
                    error.CustomerId,
                    NpgsqlDbType.Text, token);
            }

            await writer.WriteAsync(
                (int)error.ErrorType,
                NpgsqlDbType.Integer, token);

            await writer.WriteAsync(
                error.OriginalRowData,
                NpgsqlDbType.Text, token);

            string details = JsonSerializer.Serialize(
                error.Details,
                JsonOptions);

            await writer.WriteAsync(
                details,
                NpgsqlDbType.Jsonb, token);

            await writer.WriteAsync(
                error.CreatedAt,
                NpgsqlDbType.TimestampTz, token);
        }

        await writer.CompleteAsync(token);
    }
}

#region Note

/* 
Metot	Sorumluluk
WriteAsync	Batch transaction'ını yönetir.
CreateStagingTableAsync	Geçici tablo oluşturur.
CopyCustomersAsync	Geçerli müşterileri staging'e yazar.
InsertCustomersAsync	Duplicate olmayan müşterileri aktarır.
ReadDuplicateDetailsAsync	Duplicate alanlarını belirler.
CopyErrorsAsync	Hata kayıtlarını toplu olarak yazar.


Staging kullanmamızın en önemli durumu: COPY sırasında(ana tablo olan customer tablosuna) benzersiz alanlarımızdan birisi duplicate kayıt olarak kopyalanmaya çalışırsa tüm copy işlemi patlayabilir.

*/

#endregion