namespace CDIP.Application.Abstractions.Storage;

public sealed record StoredFile(
    string StorageKey,
    long FileSize,
    string FileHash);