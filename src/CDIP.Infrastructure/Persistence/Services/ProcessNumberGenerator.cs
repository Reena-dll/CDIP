using System.Globalization;
using CDIP.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CDIP.Infrastructure.Persistence.Services;

public sealed class ProcessNumberGenerator
    : IProcessNumberGenerator
{
    private readonly CDIPDbContext _dbContext;

    public ProcessNumberGenerator(CDIPDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<string> GenerateAsync(
        DateTimeOffset createdAt,
        CancellationToken cancellationToken = default)
    {
        long sequenceNumber = await _dbContext.Database
            .SqlQueryRaw<long>(
                """
                SELECT nextval('public.import_process_number_seq')
                    AS "Value"
                """)
            .SingleAsync(cancellationToken);

        return FormattableString.Invariant(
            $"IMP-{createdAt.UtcDateTime:yyyyMMdd}-{sequenceNumber:D6}");
    }
}