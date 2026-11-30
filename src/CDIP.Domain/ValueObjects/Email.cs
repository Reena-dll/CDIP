using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace CDIP.Domain.ValueObjects;

public sealed record Email
{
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

        if (!MailAddress.TryCreate(value, out var mailAddress))
            return false;

        if (!string.Equals(
            mailAddress.Address,
            value,
            StringComparison.Ordinal))
        {
            return false;
        }

        email = new Email(value);

        return true;
    }

    public override string ToString()
    {
        return "[REDACTED]";
    }
}