using CDIP.Domain.ValueObjects;

namespace CDIP.Domain.Entities;

public sealed class Customer
{
    // Identity
    public Guid Id { get; private set; }
    public string CustomerId { get; private set; }

    // Personal Information
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public NationalId NationalId { get; private set; }
    public DateOnly BirthDate { get; private set; }

    // Contact Information
    public Email Email { get; private set; }
    public string? Phone { get; private set; }

    // Source Information
    public DateTimeOffset CreatedDate { get; private set; }

    public Customer(
        string customerId,
        string firstName,
        string lastName,
        NationalId nationalId,
        Email email,
        string? phone,
        DateOnly birthDate,
        DateTimeOffset createdDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);

        ArgumentNullException.ThrowIfNull(nationalId);
        ArgumentNullException.ThrowIfNull(email);

        Id = Guid.CreateVersion7();

        CustomerId = customerId.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();

        NationalId = nationalId;
        Email = email;

        Phone = string.IsNullOrWhiteSpace(phone)
            ? null
            : phone.Trim();

        BirthDate = birthDate;
        CreatedDate = createdDate.ToUniversalTime();
    }
}