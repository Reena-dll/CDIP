using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace CDIP.Domain.ValueObjects;

public sealed record Email
{
    public const int MaxLength = 254;

    public string Value { get; }

    private Email(string value)
    {
        Value = value;
    }

    public static Email Create(string value)
    {
        if (!TryCreate(value, out var email))
        {
            throw new ArgumentException(
                "Invalid email address.", nameof(value));
        }

        return email;
    }

    public static bool TryCreate(
        string? value,
        [NotNullWhen(true)] out Email? email)
    {
        email = null;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim();

        if (value.Length > MaxLength)
            return false;

        if (!MailAddress.TryCreate(value, out var mailAddress))
            return false;

        if (!string.Equals(
            mailAddress.Address,
            value,
            StringComparison.Ordinal))
        {
            return false;
        }

        int separatorIndex = value.LastIndexOf('@');

        string localPart = value[..separatorIndex];
        string domainPart = value[(separatorIndex + 1)..]
            .ToLowerInvariant();

        email = new Email($"{localPart}@{domainPart}");

        return true;
    }

    public override string ToString()
    {
        return "[REDACTED]";
    }
}