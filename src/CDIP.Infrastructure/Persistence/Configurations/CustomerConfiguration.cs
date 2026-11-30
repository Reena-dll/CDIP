using CDIP.Domain.Entities;
using CDIP.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CDIP.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration
    : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        builder.HasKey(x => x.Id)
            .HasName("pk_customers");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(x => x.CustomerId)
            .HasColumnName("customer_id")
            .HasMaxLength(Customer.CustomerIdMaxLength)
            .UseCollation("C")
            .IsRequired();

        builder.Property(x => x.FirstName)
            .HasColumnName("first_name")
            .HasMaxLength(Customer.FirstNameMaxLength)
            .IsRequired();

        builder.Property(x => x.LastName)
            .HasColumnName("last_name")
            .HasMaxLength(Customer.LastNameMaxLength)
            .IsRequired();

        builder.Property(x => x.NationalId)
            .HasConversion(
                value => value.Value,
                value => NationalId.Create(value))
            .HasColumnName("national_id")
            .HasMaxLength(11)
            .IsRequired();

        builder.Property(x => x.Email)
            .HasConversion(
                value => value.Value,
                value => Email.Create(value))
            .HasColumnName("email")
            .HasMaxLength(Email.MaxLength)
            .UseCollation("C")
            .IsRequired();

        builder.Property(x => x.Phone)
            .HasConversion(
                value => value!.Value,
                value => PhoneNumber.Create(value))
            .HasColumnName("phone")
            .HasMaxLength(PhoneNumber.MaxLength)
            .IsRequired(false);

        builder.Property(x => x.BirthDate)
            .HasColumnName("birth_date")
            .HasColumnType("date")
            .IsRequired(false);

        builder.Property(x => x.CreatedDate)
            .HasColumnName("created_date")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // Unique indexes

        builder.HasIndex(x => x.CustomerId)
            .IsUnique()
            .HasDatabaseName("uq_customers_customer_id");

        builder.HasIndex(x => x.NationalId)
            .IsUnique()
            .HasDatabaseName("uq_customers_national_id");

        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("uq_customers_email");
    }
}