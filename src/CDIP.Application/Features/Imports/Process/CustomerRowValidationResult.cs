using CDIP.Domain.Entities;
using CDIP.Domain.ValueObjects;

namespace CDIP.Application.Features.Imports.Process;

public sealed record CustomerRowValidationResult(
    Customer? Customer,
    IReadOnlyList<ImportErrorDetail> Errors)
{
    public bool IsValid => Customer is not null;
}