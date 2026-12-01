namespace CDIP.Application.Features.Imports.Process;

public sealed record ImportBatchRow(
    CsvCustomerRow Row,
    CustomerRowValidationResult Validation);