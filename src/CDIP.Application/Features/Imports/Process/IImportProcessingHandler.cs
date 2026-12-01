namespace CDIP.Application.Features.Imports.Process;

public interface IImportProcessingHandler
{
    Task HandleAsync(
        Guid importJobId,
        CancellationToken cancellationToken = default);
}