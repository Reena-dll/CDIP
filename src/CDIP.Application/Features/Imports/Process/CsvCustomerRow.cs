namespace CDIP.Application.Features.Imports.Process;

public sealed record CsvCustomerRow(
    int RowNumber,
    string OriginalRowData,
    string? CustomerId,
    string? FirstName,
    string? LastName,
    string? NationalId,
    string? Email,
    string? Phone,
    string? BirthDate,
    string? CreatedDate,
    bool HasInvalidColumnCount = false);