using CDIP.Domain.Entities;
using CDIP.Infrastructure.Persistence.Models;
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

    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();


    public DbSet<OutboxMessage> OutboxMessages =>
        Set<OutboxMessage>();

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