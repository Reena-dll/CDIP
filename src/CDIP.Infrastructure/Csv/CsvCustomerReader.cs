using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using CDIP.Application.Abstractions.Csv;
using CDIP.Application.Features.Imports.Process;
using CsvHelper;
using CsvHelper.Configuration;

namespace CDIP.Infrastructure.Csv;

public sealed class CsvCustomerReader : ICsvCustomerReader
{
    public const int MaxRowCount = 1_000_000;

    private static readonly string[] ExpectedHeaders =
    {
        "Customer ID",
        "First Name",
        "Last Name",
        "National ID",
        "Email",
        "Phone",
        "Birth Date",
        "Created Date"
    };

    public async IAsyncEnumerable<CsvCustomerRow> ReadAsync(
        Stream content,
        [EnumeratorCancellation]
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var reader = new StreamReader(
            content,
            new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: true,
                throwOnInvalidBytes: true),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 64 * 1024,
            leaveOpen: true);

        var configuration =
            new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ",",

                // Header validation is handled manually.
                HasHeaderRecord = false,

                IgnoreBlankLines = true,
                DetectColumnCountChanges = false,
                ExceptionMessagesContainRawData = false,

                MaxFieldSize = 64 * 1024,

                BadDataFound = _ =>
                    throw new InvalidDataException(
                        "Malformed CSV data.")
            };

        using var csv = new CsvReader(
            reader,
            configuration,
            leaveOpen: true);

        var headers = await ReadRecordAsync(
            csv,
            cancellationToken);

        if (headers is null)
        {
            throw new InvalidDataException(
                "CSV header is missing.");
        }

        var indexes = ValidateHeaders(headers);

        int rowNumber = 0;

        while (true)
        {
            var fields = await ReadRecordAsync(
                csv,
                cancellationToken);

            if (fields is null)
            {
                break;
            }

            rowNumber++;

            if (rowNumber > MaxRowCount)
            {
                throw new InvalidDataException(
                    "CSV exceeds the maximum allowed row count.");
            }

            string originalRowData =
                csv.Parser.RawRecord;

            yield return new CsvCustomerRow(
                RowNumber: rowNumber,
                OriginalRowData: originalRowData,

                CustomerId: GetField(fields, indexes[0]),
                FirstName: GetField(fields, indexes[1]),
                LastName: GetField(fields, indexes[2]),
                NationalId: GetField(fields, indexes[3]),
                Email: GetField(fields, indexes[4]),
                Phone: GetField(fields, indexes[5]),
                BirthDate: GetField(fields, indexes[6]),
                CreatedDate: GetField(fields, indexes[7]),

                HasInvalidColumnCount:
                    fields.Length != ExpectedHeaders.Length);
        }

        if (rowNumber == 0)
        {
            throw new InvalidDataException(
                "CSV contains no customer records.");
        }
    }

    private static int[] ValidateHeaders(string[] headers)
    {
        var headerIndexes =
            new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < headers.Length; i++)
        {
            string header = headers[i].Trim();

            if (!headerIndexes.TryAdd(header, i))
            {
                throw new InvalidDataException(
                    "CSV contains duplicate column headers.");
            }
        }

        foreach (string expectedHeader in ExpectedHeaders)
        {
            if (!headerIndexes.ContainsKey(expectedHeader))
            {
                throw new InvalidDataException(
                    $"Required column is missing: {expectedHeader}");
            }
        }

        if (headers.Length != ExpectedHeaders.Length)
        {
            throw new InvalidDataException(
                "CSV contains unexpected columns.");
        }

        return ExpectedHeaders
            .Select(header => headerIndexes[header])
            .ToArray();
    }

    private static async Task<string[]?> ReadRecordAsync(
        CsvReader csv,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (!await csv.ReadAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();

                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (csv.Parser.RawRecord.Contains('\0'))
            {
                throw new InvalidDataException(
                    "CSV contains unsupported null characters.");
            }

            return csv.Parser.Record
                ?? throw new InvalidDataException(
                    "CSV record could not be read.");
        }
        catch (DecoderFallbackException)
        {
            throw new InvalidDataException(
                "CSV must use valid UTF-8 encoding.");
        }
        catch (CsvHelperException)
        {
            throw new InvalidDataException(
                "CSV format is invalid.");
        }
    }

    private static string? GetField(
        string[] fields,
        int index)
    {
        return index < fields.Length
            ? fields[index]
            : null;
    }
}