namespace CDIP.Application.Features.Imports.Process;

public sealed record BatchWriteResult(
    int SuccessfulRows,
    int FailedRows,
    int DuplicateRows,
    bool AlreadyCommitted = false)
{
    public int ProcessedRows =>
        SuccessfulRows + FailedRows + DuplicateRows;
}