using CDIP.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CDIP.Infrastructure.Persistence.Configurations;

public sealed class ImportJobConfiguration
    : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> builder)
    {
        builder.ToTable("import_jobs", table =>
        {
            table.HasCheckConstraint(
                "ck_import_jobs_status",
                "status IN (1, 2, 3, 4, 5)");

            table.HasCheckConstraint(
                "ck_import_jobs_file_size",
                "file_size > 0");

            table.HasCheckConstraint(
                "ck_import_jobs_non_negative_rows",
                """
                processed_rows >= 0
                AND successful_rows >= 0
                AND failed_rows >= 0
                AND duplicate_rows >= 0
                AND (total_rows IS NULL OR total_rows >= 0)
                """);

            table.HasCheckConstraint(
                "ck_import_jobs_row_consistency",
                """
                processed_rows =
                    successful_rows::bigint
                    + failed_rows
                    + duplicate_rows
                """);

            table.HasCheckConstraint(
                "ck_import_jobs_total_rows",
                "total_rows IS NULL OR processed_rows <= total_rows");

            table.HasCheckConstraint(
                "ck_import_jobs_retry_count",
                "retry_count >= 0 AND retry_count <= 5");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_import_jobs");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(x => x.ProcessNumber)
            .HasColumnName("process_number")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.FileName)
            .HasColumnName("file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(x => x.FileSize)
            .HasColumnName("file_size")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(x => x.FileHash)
            .HasColumnName("file_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.StorageKey)
            .HasColumnName("storage_key")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<int>()
            .IsRequired();

        // Row counters

        builder.Property(x => x.TotalRows)
            .HasColumnName("total_rows")
            .IsRequired(false);

        builder.Property(x => x.ProcessedRows)
            .HasColumnName("processed_rows")
            .IsRequired();

        builder.Property(x => x.SuccessfulRows)
            .HasColumnName("successful_rows")
            .IsRequired();

        builder.Property(x => x.FailedRows)
            .HasColumnName("failed_rows")
            .IsRequired();

        builder.Property(x => x.DuplicateRows)
            .HasColumnName("duplicate_rows")
            .IsRequired();

        builder.Property(x => x.FailureReason)
            .HasColumnName("failure_reason")
            .HasColumnType("text")
            .IsRequired(false);

        // Date fields

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.StartedAt)
            .HasColumnName("started_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);

        builder.Property(x => x.CompletedAt)
            .HasColumnName("completed_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(false);

        // Computed property

        builder.Ignore(x => x.ProgressPercentage);

        // Indexes

        builder.HasIndex(x => x.ProcessNumber)
            .IsUnique()
            .HasDatabaseName("uq_import_jobs_process_number");

        builder.HasIndex(x => x.FileHash)
            .IsUnique()
            .HasDatabaseName("uq_import_jobs_file_hash");

        builder.HasIndex(x => new { x.Status, x.CreatedAt })
            .HasDatabaseName("ix_import_jobs_status_created_at");

        builder.HasIndex(x => x.CreatedAt)
            .HasDatabaseName("ix_import_jobs_created_at");

        builder.Property<Guid?>("LeaseToken")
            .HasColumnName("lease_token")
            .HasColumnType("uuid");

        builder.Property<DateTimeOffset?>("LeaseExpiresAt")
            .HasColumnName("lease_expires_at")
            .HasColumnType("timestamp with time zone");

        builder.Property<int>("RetryCount")
            .HasColumnName("retry_count")
            .HasDefaultValue(0);

        builder.Property<string?>("LastProcessingError")
            .HasColumnName("last_processing_error")
            .HasMaxLength(200);
    }
}