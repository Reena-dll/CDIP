using System.Diagnostics;
using System.Security.Cryptography;
using CDIP.Application.Abstractions.Csv;
using CDIP.Application.Abstractions.Persistence;
using CDIP.Application.Abstractions.Storage;

namespace CDIP.Application.Features.Imports.Process;

public sealed class ImportProcessingHandler //Burası bütün geliştirdiğimiz servislerin birbirine bağlandığı use case.
    : IImportProcessingHandler
{
    private static readonly TimeSpan RenewalInterval =
        TimeSpan.FromSeconds(30);

    private readonly IImportJobProcessingStore _jobStore;
    private readonly IFileStorage _fileStorage;
    private readonly ICsvCustomerReader _csvReader;
    private readonly CustomerRowValidator _validator;
    private readonly IImportBatchWriter _batchWriter;

    public ImportProcessingHandler(
        IImportJobProcessingStore jobStore,
        IFileStorage fileStorage,
        ICsvCustomerReader csvReader,
        CustomerRowValidator validator,
        IImportBatchWriter batchWriter)
    {
        _jobStore = jobStore;
        _fileStorage = fileStorage;
        _csvReader = csvReader;
        _validator = validator;
        _batchWriter = batchWriter;
    }

    public async Task HandleAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default)
    {
        // 1. Acquire exclusive processing ownership.

        var state = await _jobStore.AcquireAsync(
            importJobId,
            cancellationToken);

        if (state is null)
        {
            // Job is terminal or no longer exists.
            return;
        }

        var leaseToken = state.LeaseToken;
        bool preflightCompleted = false;
        var heartbeat = Stopwatch.StartNew();

        async Task RenewIfRequiredAsync()
        {
            if (heartbeat.Elapsed < RenewalInterval)
            {
                return;
            }

            await _jobStore.RenewAsync(
                importJobId,
                leaseToken,
                cancellationToken);

            heartbeat.Restart();
        }

        try
        {
            // 2. Open stored CSV file.

            await using var stream =
                await _fileStorage.OpenReadAsync(
                    state.StorageKey,
                    cancellationToken);

            if (!stream.CanSeek)
            {
                throw new InvalidOperationException(
                    "Import requires seekable file storage.");
            }

            // 3. Verify file integrity.

            var actualHash = await ComputeHashAsync(
                stream,
                RenewIfRequiredAsync,
                cancellationToken);

            if (!string.Equals(
                state.FileHash,
                actualHash,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    "Stored file integrity check failed.");
            }

            stream.Seek(0, SeekOrigin.Begin);

            // 4. Pre-validate CSV and count records.

            int totalRows = 0;

            await foreach (var row in _csvReader.ReadAsync(
                stream,
                cancellationToken))
            {
                totalRows++;

                await RenewIfRequiredAsync();
            }

            if (state.TotalRows.HasValue &&
                state.TotalRows.Value != totalRows)
            {
                throw new InvalidDataException(
                    "CSV row count differs from the original import.");
            }

            if (state.ProcessedRows > totalRows)
            {
                throw new InvalidOperationException(
                    "Import checkpoint exceeds total rows.");
            }
            preflightCompleted = true;
            await _jobStore.SetTotalRowsAsync(
                importJobId,
                leaseToken,
                totalRows,
                cancellationToken);

            heartbeat.Restart();

            // 5. Resume from the last committed checkpoint.

            stream.Seek(0, SeekOrigin.Begin);

            int batchNumber = state.NextBatchNumber;

            var batch = new List<ImportBatchRow>(
                IImportBatchWriter.BatchSize);

            await foreach (var row in _csvReader.ReadAsync(
                stream,
                cancellationToken))
            {
                await RenewIfRequiredAsync();

                if (row.RowNumber <= state.ProcessedRows)
                {
                    continue;
                }

                // 6. Validate customer row.

                var validation = _validator.Validate(
                    row,
                    state.ValidationTime);

                batch.Add(new ImportBatchRow(
                    row,
                    validation));

                // 7. Persist full batch.

                if (batch.Count ==
                    IImportBatchWriter.BatchSize)
                {
                    await _batchWriter.WriteAsync(
                        importJobId,
                        leaseToken,
                        batchNumber,
                        batch,
                        cancellationToken);

                    batchNumber++;

                    batch.Clear();

                    heartbeat.Restart();
                }
            }

            // 8. Persist remaining rows.

            if (batch.Count > 0)
            {
                await _batchWriter.WriteAsync(
                    importJobId,
                    leaseToken,
                    batchNumber,
                    batch,
                    cancellationToken);
            }

            // 9. Complete import.

            await _jobStore.CompleteAsync(
                importJobId,
                leaseToken,
                cancellationToken);
        }
        catch (InvalidDataException exception)
             when (!preflightCompleted)
        {
            // Permanent file-level error.
            await _jobStore.FailAsync(
                importJobId,
                leaseToken,
                exception.Message,
                cancellationToken);
        }

        catch (Exception exception)
            when (!cancellationToken.IsCancellationRequested &&
          exception is not ImportLeaseException)
        {
            bool exhausted = await _jobStore.RegisterFailureAsync(
                importJobId,
                leaseToken,
                exception.GetType().Name,
                cancellationToken);

            if (!exhausted)
            {
                throw;
            }
        }

        finally
        {
            // Release ownership even after cancellation.
            // Expiration is the fallback if PostgreSQL
            // is temporarily unavailable.

            using var releaseTimeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            try
            {
                await _jobStore.ReleaseAsync(
                    importJobId,
                    leaseToken,
                    releaseTimeout.Token);
            }
            catch (Exception)
            {
                // Do not hide the original processing result.
                // An abandoned lease expires automatically.
            }
        }
    }

    private static async Task<string> ComputeHashAsync(
        Stream stream,
        Func<Task> renewLease,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(
            HashAlgorithmName.SHA256);

        var buffer = new byte[64 * 1024];

        int bytesRead;

        while ((bytesRead = await stream.ReadAsync(
            buffer.AsMemory(),
            cancellationToken)) > 0)
        {
            hash.AppendData(
                buffer,
                0,
                bytesRead);

            await renewLease();
        }

        return Convert.ToHexString(
            hash.GetHashAndReset())
            .ToLowerInvariant();
    }
}

#region Note

/* 
Senaryo	Sonuç
Yeni ImportJob	Processing durumuna geçer.
Başka Worker işliyor	Lease hatası oluşur, mesaj yeniden kuyruğa alınır.
Daha önce tamamlanmış ImportJob	Tekrar işlenmez, ACK edilir.
CSV başlıkları hatalı	Failed
Dosyanın SHA-256 değeri değişmiş	Failed
1 milyon satır sınırı aşılmış	Failed
Bazı müşteriler geçersiz veya duplicate	PartiallyCompleted
Bütün müşteriler başarılı	Completed
PostgreSQL bağlantısı kopmuş	İşlem yeniden denenir.
Worker kapanmış	Son commit edilen checkpoint'ten devam eder.
*/
#endregion