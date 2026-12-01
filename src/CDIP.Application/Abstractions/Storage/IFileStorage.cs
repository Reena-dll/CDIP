namespace CDIP.Application.Abstractions.Storage;

public interface IFileStorage
{
    Task<StoredFile> SaveAsync(
        Stream content,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}