using System.Globalization;
using CDIP.Domain.Entities;
using CDIP.Domain.ValueObjects;

namespace CDIP.Application.Features.Imports.Process;

public sealed class CustomerRowValidator
{
    private static readonly string[] CreatedDateFormats =
    {
        "yyyy-MM-dd",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"
    };

    public CustomerRowValidationResult Validate(
        CsvCustomerRow row,
        DateTimeOffset validationTime)
    {
        ArgumentNullException.ThrowIfNull(row);

        var errors = new List<ImportErrorDetail>();

        if (row.HasInvalidColumnCount)
        {
            errors.Add(new ImportErrorDetail(
                "INVALID_COLUMN_COUNT",
                "The row must contain exactly eight fields."));

            return new CustomerRowValidationResult(
                null,
                errors.AsReadOnly());
        }

        string customerId = ValidateRequiredString(
            row.CustomerId,
            "Customer ID",
            Customer.CustomerIdMaxLength,
            errors);

        string firstName = ValidateRequiredString(
            row.FirstName,
            "First Name",
            Customer.FirstNameMaxLength,
            errors);

        string lastName = ValidateRequiredString(
            row.LastName,
            "Last Name",
            Customer.LastNameMaxLength,
            errors);

        // National ID

        if (!NationalId.TryCreate(
            row.NationalId,
            out var nationalId))
        {
            errors.Add(new ImportErrorDetail(
                "INVALID_NATIONAL_ID",
                "National ID is invalid.",
                "National ID"));
        }

        // Email

        if (!Email.TryCreate(
            row.Email,
            out var email))
        {
            errors.Add(new ImportErrorDetail(
                "INVALID_EMAIL",
                "Email address is invalid.",
                "Email"));
        }

        // Phone - optional

        PhoneNumber? phone = null;

        if (!string.IsNullOrWhiteSpace(row.Phone) &&
            !PhoneNumber.TryCreate(row.Phone, out phone))
        {
            errors.Add(new ImportErrorDetail(
                "INVALID_PHONE",
                "Phone number is invalid.",
                "Phone"));
        }

        // Birth Date - optional

        DateOnly today = DateOnly.FromDateTime(
            validationTime.UtcDateTime);

        DateOnly? birthDate = null;

        if (!string.IsNullOrWhiteSpace(row.BirthDate))
        {
            if (DateOnly.TryParseExact(
                row.BirthDate.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedBirthDate))
            {
                birthDate = parsedBirthDate;

                if (parsedBirthDate > today)
                {
                    errors.Add(new ImportErrorDetail(
                        "FUTURE_BIRTH_DATE",
                        "Birth date cannot be in the future.",
                        "Birth Date"));
                }
            }
            else
            {
                errors.Add(new ImportErrorDetail(
                    "INVALID_BIRTH_DATE",
                    "Birth date format must be yyyy-MM-dd.",
                    "Birth Date"));
            }
        }

        // Created Date - required

        bool createdDateIsValid =
            DateTimeOffset.TryParseExact(
                row.CreatedDate?.Trim(),
                CreatedDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal |
                DateTimeStyles.AdjustToUniversal,
                out var createdDate);

        if (!createdDateIsValid)
        {
            errors.Add(new ImportErrorDetail(
                "INVALID_CREATED_DATE",
                "Created date is invalid.",
                "Created Date"));
        }
        else
        {
            if (createdDate > validationTime)
            {
                errors.Add(new ImportErrorDetail(
                    "FUTURE_CREATED_DATE",
                    "Created date cannot be in the future.",
                    "Created Date"));
            }

            if (birthDate.HasValue &&
                DateOnly.FromDateTime(createdDate.UtcDateTime)
                    < birthDate.Value)
            {
                errors.Add(new ImportErrorDetail(
                    "CREATED_DATE_BEFORE_BIRTH",
                    "Created date cannot precede birth date.",
                    "Created Date"));
            }
        }

        // Return all validation errors.

        if (errors.Count > 0)
        {
            return new CustomerRowValidationResult(
                null,
                errors.AsReadOnly());
        }

        // Domain remains the final validation boundary.

        var customer = new Customer(
            customerId: customerId,
            firstName: firstName,
            lastName: lastName,
            nationalId: nationalId!,
            email: email!,
            phone: phone,
            birthDate: birthDate,
            createdDate: createdDate,
            validationTime: validationTime);

        return new CustomerRowValidationResult(
            customer,
            Array.Empty<ImportErrorDetail>());
    }

    private static string ValidateRequiredString(
        string? value,
        string fieldName,
        int maxLength,
        ICollection<ImportErrorDetail> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new ImportErrorDetail(
                "REQUIRED_FIELD",
                $"{fieldName} is required.",
                fieldName));

            return string.Empty;
        }

        value = value.Trim();

        if (value.Length > maxLength)
        {
            errors.Add(new ImportErrorDetail(
                "MAX_LENGTH_EXCEEDED",
                $"{fieldName} cannot exceed {maxLength} characters.",
                fieldName));
        }

        return value;
    }
}