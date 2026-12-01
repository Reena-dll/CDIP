using CDIP.Application.Features.Imports.Process;

namespace CDIP.Application.Abstractions.Csv;

public interface ICsvCustomerReader
{
    IAsyncEnumerable<CsvCustomerRow> ReadAsync(
        Stream content,
        CancellationToken cancellationToken = default);
}