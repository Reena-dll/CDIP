namespace CDIP.Application.Abstractions.Persistence;

public interface IProcessNumberGenerator
{
    Task<string> GenerateAsync(
        DateTimeOffset createdAt,
        CancellationToken cancellationToken = default);
}