using System.Diagnostics.CodeAnalysis;

namespace CDIP.Domain.ValueObjects;

public sealed record PhoneNumber
{
    public const int MaxLength = 13;

    public string Value { get; }

    private PhoneNumber(string value)
    {
        Value = value;
    }

    public static PhoneNumber Create(string value)
    {
        if (!TryCreate(value, out var phoneNumber))
        {
            throw new ArgumentException(
                "Invalid Turkish phone number.", nameof(value));
        }

        return phoneNumber;
    }

    public static bool TryCreate(
        string? value,
        [NotNullWhen(true)] out PhoneNumber? phoneNumber)
    {
        phoneNumber = null;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim()
            .Replace(" ", "")
            .Replace("-", "")
            .Replace("(", "")
            .Replace(")", "");

        if (value.StartsWith("+90", StringComparison.Ordinal))
        {
            value = value[3..];
        }
        else if (value.StartsWith("0090", StringComparison.Ordinal))
        {
            value = value[4..];
        }
        else if (value.StartsWith("0", StringComparison.Ordinal))
        {
            value = value[1..];
        }

        if (value.Length != 10)
            return false;

        foreach (char digit in value)
        {
            if (digit < '0' || digit > '9')
                return false;
        }

        bool supportedPrefix =
            value[0] is '2' or '3' or '4' or '5' ||
            value[..3] is "800" or "811" or "812"
                or "850" or "888" or "898" or "900";

        if (!supportedPrefix)
            return false;

        phoneNumber = new PhoneNumber($"+90{value}");

        return true;
    }

    public override string ToString()
    {
        return "[REDACTED]";
    }
}