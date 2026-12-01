namespace CDIP.Application.Features.Imports.Create;

public sealed record CreateImportCommand(
    string FileName,
    Stream Content);