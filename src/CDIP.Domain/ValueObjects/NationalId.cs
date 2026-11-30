using System.Diagnostics.CodeAnalysis;

namespace CDIP.Domain.ValueObjects;

public sealed record NationalId // record olma sebebi: Value Object'lerde değer eşitliği istiyoruz.
{
    public string Value { get; }

    private NationalId(string value)
    {
        Value = value;
    }

    public static NationalId Create(string value)
    {
        if (!TryCreate(value, out var nationalId))
        {
            throw new ArgumentException(
                "Invalid national ID.", nameof(value));
        }

        return nationalId;
    }

    public static bool TryCreate(
        string? value,
        [NotNullWhen(true)] out NationalId? nationalId)
    {
        nationalId = null;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim();

        if (value.Length != 11 || value[0] == '0')
            return false;

        foreach (char digit in value)
        {
            if (digit < '0' || digit > '9')
                return false;
        }

        int oddSum =
            (value[0] - '0') +
            (value[2] - '0') +
            (value[4] - '0') +
            (value[6] - '0') +
            (value[8] - '0');

        int evenSum =
            (value[1] - '0') +
            (value[3] - '0') +
            (value[5] - '0') +
            (value[7] - '0');

        int tenthDigit =
            ((oddSum * 7 - evenSum) % 10 + 10) % 10;

        if (tenthDigit != value[9] - '0')
            return false;

        int total = oddSum + evenSum + tenthDigit;

        if (total % 10 != value[10] - '0')
            return false;

        nationalId = new NationalId(value);

        return true;
    }

    public override string ToString()
    {
        return "[REDACTED]";
    }



    #region kuralSeti
    /* 
    Kural	Kontrol
    Boş olamaz	Null / WhiteSpace
    11 haneli olmalıdır	Length
    İlk hane sıfır olamaz	First Digit
    Yalnızca ASCII rakam içermelidir	Numeric Validation
    10. hane algoritmaya uygun olmalıdır	Checksum
    11. hane algoritmaya uygun olmalıdır	Checksum
    */
    #endregion
}