using System.Text.Json;
using CDIP.Domain.Entities;
using CDIP.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CDIP.Infrastructure.Persistence.Configurations;

public sealed class ImportErrorConfiguration
    : IEntityTypeConfiguration<ImportError>
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<ImportError> builder)
    {
        builder.ToTable("import_errors", table =>
        {
            table.HasCheckConstraint(
                "ck_import_errors_row_number",
                "row_number > 0");

            table.HasCheckConstraint(
                "ck_import_errors_type",
                "error_type IN (1, 2)");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_import_errors");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(x => x.ImportJobId)
            .HasColumnName("import_job_id")
            .IsRequired();

        builder.Property(x => x.RowNumber)
            .HasColumnName("row_number")
            .IsRequired();

        builder.Property(x => x.CustomerId)
            .HasColumnName("customer_id")
            .HasColumnType("text")
            .IsRequired(false);

        builder.Property(x => x.ErrorType)
            .HasColumnName("error_type")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(x => x.OriginalRowData)
            .HasColumnName("original_row_data")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.Details)
            .HasColumnName("details")
            .HasColumnType("jsonb")
            .HasConversion(
                value => SerializeDetails(value),
                value => DeserializeDetails(value))
            .IsRequired()
            .Metadata.SetValueComparer(
                new ValueComparer<IReadOnlyList<ImportErrorDetail>>(
                    (left, right) =>
                        ReferenceEquals(left, right) ||
                        (left != null &&
                         right != null &&
                         left.SequenceEqual(right)),
                    value => value.Aggregate(
                        0,
                        (hash, item) => HashCode.Combine(hash, item)),
                    value => Array.AsReadOnly(value.ToArray())));

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // Foreign key

        builder.HasOne<ImportJob>()
            .WithMany()
            .HasForeignKey(x => x.ImportJobId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_import_errors_import_jobs");

        // Indexes

        builder.HasIndex(x => new
        {
            x.ImportJobId,
            x.RowNumber
        })
            .IsUnique()
            .HasDatabaseName("uq_import_errors_job_row");
    }

    private static string SerializeDetails(
        IReadOnlyList<ImportErrorDetail> details)
    {
        return JsonSerializer.Serialize(details, JsonOptions);
    }

    private static IReadOnlyList<ImportErrorDetail> DeserializeDetails(
        string json)
    {
        var details =
            JsonSerializer.Deserialize<ImportErrorDetail[]>(
                json,
                JsonOptions)
            ?? throw new JsonException(
                "Import error details cannot be null.");

        return Array.AsReadOnly(details);
    }
}