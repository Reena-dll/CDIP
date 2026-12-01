namespace CDIP.Application.Features.Imports.Process;

public sealed class ImportLeaseException : Exception
{
    public ImportLeaseException(string message)
        : base(message)
    {
    }
}