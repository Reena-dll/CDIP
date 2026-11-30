namespace CDIP.Domain.ValueObjects;

public sealed record ImportErrorDetail
{
    public string ErrorCode { get; }
    public string ErrorMessage { get; }
    public string? InvalidField { get; }

    public ImportErrorDetail(
        string errorCode,
        string errorMessage,
        string? invalidField = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        ErrorCode = errorCode.Trim();
        ErrorMessage = errorMessage.Trim();

        InvalidField = string.IsNullOrWhiteSpace(invalidField)
            ? null
            : invalidField.Trim();
    }
}