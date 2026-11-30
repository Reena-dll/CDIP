using CDIP.Domain.Enums;

namespace CDIP.Domain.Entities;

public sealed class ImportJob // inheritance kullanımı kapalı. Performans kazanımı elde etmek için. Bu sınıfdan başka bir sınıf türetilmeyecek.
{
    // Identity
    public Guid Id { get; private set; }
    public string ProcessNumber { get; private set; } // private kullanım amacı Entity kendi iş kurallarını ve tutarlılığını korur.

    // File Information
    public string FileName { get; private set; }
    public long FileSize { get; private set; }
    public string FileHash { get; private set; }
    public string StorageKey { get; private set; }

    // Processing Information
    public ImportJobStatus Status { get; private set; }
    public int? TotalRows { get; private set; }
    public int ProcessedRows { get; private set; }
    public int SuccessfulRows { get; private set; }
    public int FailedRows { get; private set; }
    public int DuplicateRows { get; private set; }
    public string? FailureReason { get; private set; }

    // Audit Information
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public decimal? ProgressPercentage
    {
        get
        {
            if (!TotalRows.HasValue)
            {
                return null;
            }

            if (TotalRows.Value == 0)
            {
                return Status == ImportJobStatus.Completed
                    ? 100m
                    : 0m;
            }

            if (ProcessedRows == TotalRows.Value)
            {
                return 100m;
            }

            decimal percentage =
                (decimal)ProcessedRows / TotalRows.Value * 100;

            return Math.Min(
                99.99m,
                Math.Round(percentage, 2));
        }
    }

    public ImportJob( // Geçersiz bir ImportJob nesnesi oluşturulmasını engellemek için Constructor kullanıldı ( GUARD CLAUSES )
        string processNumber,
        string fileName,
        long fileSize,
        string fileHash,
        string storageKey,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fileSize);

        Id = Guid.CreateVersion7();
        ProcessNumber = processNumber;

        FileName = fileName;
        FileSize = fileSize;
        FileHash = fileHash;
        StorageKey = storageKey;

        Status = ImportJobStatus.Pending;

        TotalRows = null;
        ProcessedRows = 0;
        SuccessfulRows = 0;
        FailedRows = 0;
        DuplicateRows = 0;

        CreatedAt = createdAt.ToUniversalTime();
        UpdatedAt = CreatedAt;
    }

    private ImportJob()
    {
        ProcessNumber = null!;
        FileName = null!;
        FileHash = null!;
        StorageKey = null!;
    }
    public void Start(DateTimeOffset startedAt)
    {
        if (Status != ImportJobStatus.Pending)
        {
            throw new InvalidOperationException(
                $"Cannot start an import job with status '{Status}'."); // Bir ImportJob yalnızca Pending durumundaysa ilk defa başlayabilir.
        }

        EnsureChronologicalOrder(startedAt);
        Status = ImportJobStatus.Processing;

        StartedAt = startedAt.ToUniversalTime();
        UpdatedAt = StartedAt.Value;
    }


    public void Complete(DateTimeOffset completedAt)
    {
        if (Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Cannot complete an import job with status '{Status}'.");
        }

        if (!TotalRows.HasValue)
        {
            throw new InvalidOperationException(
                "Total row count has not been determined.");
        }

        if (ProcessedRows != TotalRows.Value)
        {
            throw new InvalidOperationException(
                "Cannot complete an import job before all rows are processed.");
        }

        EnsureChronologicalOrder(completedAt);


        Status = FailedRows > 0 || DuplicateRows > 0
            ? ImportJobStatus.PartiallyCompleted
            : ImportJobStatus.Completed;

        CompletedAt = completedAt.ToUniversalTime();
        UpdatedAt = CompletedAt.Value;
    }

    public void Fail(string reason, DateTimeOffset failedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != ImportJobStatus.Pending &&
            Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Cannot fail an import job with status '{Status}'.");
        }

        EnsureChronologicalOrder(failedAt);

        Status = ImportJobStatus.Failed;
        FailureReason = reason;

        CompletedAt = failedAt.ToUniversalTime();
        UpdatedAt = CompletedAt.Value;

        #region methodNote
        /* 
                   Bu metodu yalnızca işin devam ettirilemeyeceğine karar verdiğimizde çağıracağız.
                   Hata senaryosu	Fail() çağrılır mı?
                   PostgreSQL geçici bağlantı hatası	Hayır
                   Worker beklenmedik şekilde kapandı	Hayır
                   Bir müşterinin TCKN bilgisi geçersiz	Hayır
                   Bir müşterinin email bilgisi hatalı	Hayır
                   Mükerrer müşteri bulundu	Hayır
                   CSV dosyası işlenemeyecek şekilde bozuk	Evet
                   Retry hakkı tükendi ve recovery mümkün değil	Evet
                   Dosyaya kalıcı olarak erişilemiyor	Evet
                   */
        #endregion
    }


    public void SetTotalRows(int totalRows, DateTimeOffset updatedAt)
    {
        if (Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Cannot set total rows with status '{Status}'.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(totalRows);

        if (TotalRows.HasValue)
        {
            if (TotalRows.Value == totalRows)
            {
                return;
            }

            throw new InvalidOperationException(
                "Total row count has already been determined.");
        }

        EnsureChronologicalOrder(updatedAt);

        TotalRows = totalRows;
        UpdatedAt = updatedAt.ToUniversalTime();
        #region methodNote
        /* 
        Senaryo	Sonuç
        TotalRows = -100	Exception
        TotalRows = 1.000.000	Başarılı
        Pending durumunda çağrılması	Exception
        Completed durumunda çağrılması	Exception
        Aynı toplam kayıt sayısının tekrar verilmesi	Değişiklik yapılmaz
        Belirlenen kayıt sayısının farklı bir değerle değiştirilmesi	Exception
        */
        #endregion
    }

    public void RegisterBatchResult(int successfulRows, int failedRows, int duplicateRows, DateTimeOffset updatedAt) // Her batch işleminden sonra kayıt altında tutulması gereken metot.
    {
        if (Status != ImportJobStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Cannot register batch result with status '{Status}'.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(successfulRows);
        ArgumentOutOfRangeException.ThrowIfNegative(failedRows);
        ArgumentOutOfRangeException.ThrowIfNegative(duplicateRows);

        if (!TotalRows.HasValue)
        {
            throw new InvalidOperationException(
                "Total row count has not been determined.");
        }

        long batchTotalRows =
            (long)successfulRows + failedRows + duplicateRows;

        if (batchTotalRows == 0)
        {
            throw new ArgumentException(
                "Batch must contain at least one processed row.");
        }

        if (ProcessedRows + batchTotalRows > TotalRows.Value)
        {
            throw new InvalidOperationException(
                "Processed rows cannot exceed total rows.");
        }

        EnsureChronologicalOrder(updatedAt);

        SuccessfulRows += successfulRows;
        FailedRows += failedRows;
        DuplicateRows += duplicateRows;

        ProcessedRows += (int)batchTotalRows;

        UpdatedAt = updatedAt.ToUniversalTime();
    }

    private void EnsureChronologicalOrder(DateTimeOffset timestamp) //Güncelleme tarihi kontrolü. Geçmiş kayıt girilemez.
    {
        if (timestamp < UpdatedAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timestamp),
                "Timestamp cannot be earlier than the last update time.");
        }
    }

}