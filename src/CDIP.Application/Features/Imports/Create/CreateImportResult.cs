using CDIP.Domain.Enums;

namespace CDIP.Application.Features.Imports.Create;

public sealed record CreateImportResult(
    Guid ImportJobId,
    string ProcessNumber,
    ImportJobStatus Status,
    DateTimeOffset CreatedAt,
    bool IsDuplicateUpload = false);