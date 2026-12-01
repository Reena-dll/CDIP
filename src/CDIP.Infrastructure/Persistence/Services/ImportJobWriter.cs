using CDIP.Application.Abstractions.Persistence;
using CDIP.Domain.Entities;
using CDIP.Infrastructure.Persistence.Models;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ImportJobWriter : IImportJobWriter
{
    private readonly CDIPDbContext _dbContext;

    public ImportJobWriter(CDIPDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task CreateWithOutboxAsync(
        ImportJob importJob,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(importJob);

        var outboxMessage =
            OutboxMessage.CreateImportRequested(importJob);

        _dbContext.ImportJobs.Add(importJob);

        _dbContext.OutboxMessages.Add(outboxMessage);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }
}