
using CDIP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CDIP.Infrastructure.Persistence;

public sealed class CDIPDbContext : DbContext
{
    public CDIPDbContext(
        DbContextOptions<CDIPDbContext> options)
        : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();

    public DbSet<ImportError> ImportErrors => Set<ImportError>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CDIPDbContext).Assembly);

        modelBuilder.HasSequence<long>(
                "import_process_number_seq")
            .StartsAt(1)
            .IncrementsBy(1);
    }
}