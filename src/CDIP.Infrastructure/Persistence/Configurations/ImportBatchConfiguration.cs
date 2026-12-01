using CDIP.Domain.Entities;
using CDIP.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CDIP.Infrastructure.Persistence.Configurations;

public sealed class ImportBatchConfiguration
    : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(
        EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable("import_batches", table =>
        {
            table.HasCheckConstraint(
                "ck_import_batches_range",
                """
                batch_number > 0
                AND start_row_number > 0
                AND end_row_number >= start_row_number
                AND total_rows = end_row_number - start_row_number + 1
                """);

            table.HasCheckConstraint(
                "ck_import_batches_counters",
                """
                successful_rows >= 0
                AND failed_rows >= 0
                AND duplicate_rows >= 0
                AND total_rows =
                    successful_rows::bigint
                    + failed_rows
                    + duplicate_rows
                """);
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_import_batches");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(x => x.ImportJobId)
            .HasColumnName("import_job_id");

        builder.Property(x => x.BatchNumber)
            .HasColumnName("batch_number");

        builder.Property(x => x.StartRowNumber)
            .HasColumnName("start_row_number");

        builder.Property(x => x.EndRowNumber)
            .HasColumnName("end_row_number");

        builder.Property(x => x.TotalRows)
            .HasColumnName("total_rows");

        builder.Property(x => x.SuccessfulRows)
            .HasColumnName("successful_rows");

        builder.Property(x => x.FailedRows)
            .HasColumnName("failed_rows");

        builder.Property(x => x.DuplicateRows)
            .HasColumnName("duplicate_rows");

        builder.Property(x => x.CompletedAt)
            .HasColumnName("completed_at")
            .HasColumnType("timestamp with time zone");

        builder.HasOne<ImportJob>()
            .WithMany()
            .HasForeignKey(x => x.ImportJobId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(
                "fk_import_batches_import_jobs");

        builder.HasIndex(x => new
            {
                x.ImportJobId,
                x.BatchNumber
            })
            .IsUnique()
            .HasDatabaseName(
                "uq_import_batches_job_batch");
    }
}