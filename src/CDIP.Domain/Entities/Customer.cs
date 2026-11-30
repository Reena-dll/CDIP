using CDIP.Domain.ValueObjects;

namespace CDIP.Domain.Entities;

public sealed class Customer
{
    public const int CustomerIdMaxLength = 50;
    public const int FirstNameMaxLength = 100;
    public const int LastNameMaxLength = 100;

    // Identity
    public Guid Id { get; private set; }
    public string CustomerId { get; private set; }

    // Personal Information
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public NationalId NationalId { get; private set; }
    public DateOnly? BirthDate { get; private set; }

    // Contact Information
    public Email Email { get; private set; }
    public PhoneNumber? Phone { get; private set; }

    // Source Information
    public DateTimeOffset CreatedDate { get; private set; }

    public Customer(
        string customerId,
        string firstName,
        string lastName,
        NationalId nationalId,
        Email email,
        PhoneNumber? phone,
        DateOnly? birthDate,
        DateTimeOffset createdDate,
        DateTimeOffset validationTime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);

        ArgumentNullException.ThrowIfNull(nationalId);
        ArgumentNullException.ThrowIfNull(email);

        customerId = customerId.Trim();
        firstName = firstName.Trim();
        lastName = lastName.Trim();

        EnsureMaxLength(
            customerId, CustomerIdMaxLength, nameof(customerId));

        EnsureMaxLength(
            firstName, FirstNameMaxLength, nameof(firstName));

        EnsureMaxLength(
            lastName, LastNameMaxLength, nameof(lastName));

        var today = DateOnly.FromDateTime(
            validationTime.UtcDateTime);

        if (birthDate.HasValue && birthDate.Value > today)
        {
            throw new ArgumentOutOfRangeException(
                nameof(birthDate),
                "Birth date cannot be in the future.");
        }

        if (createdDate > validationTime)
        {
            throw new ArgumentOutOfRangeException(
                nameof(createdDate),
                "Created date cannot be in the future.");
        }

        if (birthDate.HasValue &&
            DateOnly.FromDateTime(createdDate.UtcDateTime)
                < birthDate.Value)
        {
            throw new ArgumentOutOfRangeException(
                nameof(createdDate),
                "Created date cannot be earlier than birth date.");
        }

        Id = Guid.CreateVersion7();

        CustomerId = customerId;
        FirstName = firstName;
        LastName = lastName;

        NationalId = nationalId;
        Email = email;
        Phone = phone;

        BirthDate = birthDate;
        CreatedDate = createdDate.ToUniversalTime();
    }

    private Customer()
    {
        CustomerId = null!;
        FirstName = null!;
        LastName = null!;
        NationalId = null!;
        Email = null!;
    }
    private static void EnsureMaxLength(
        string value,
        int maxLength,
        string parameterName)
    {
        if (value.Length > maxLength)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                $"Value cannot exceed {maxLength} characters.");
        }
    }
}