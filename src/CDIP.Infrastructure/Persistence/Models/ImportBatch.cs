namespace CDIP.Infrastructure.Persistence.Models;

public sealed class ImportBatch // Domain de tutmaya gerek yok. Tamamen PostgreSQL ve Batch işlemleri için kullanılacak bir model. İş kurallarıyla bir alakası yok.
{
    public Guid Id { get; init; }

    public Guid ImportJobId { get; init; }

    public int BatchNumber { get; init; }

    public int StartRowNumber { get; init; }

    public int EndRowNumber { get; init; }

    public int TotalRows { get; init; }

    public int SuccessfulRows { get; init; }

    public int FailedRows { get; init; }

    public int DuplicateRows { get; init; }

    public DateTimeOffset CompletedAt { get; init; }
}