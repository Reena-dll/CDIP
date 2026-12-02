using System.Security.Cryptography;
using System.Text;

namespace CDIP.Api.Middleware;

public sealed class ApiKeyMiddleware
{
    public const string HeaderName = "X-Api-Key";

    private readonly RequestDelegate _next;
    private readonly byte[] _expectedHash;

    public ApiKeyMiddleware(
        RequestDelegate next,
        IConfiguration configuration)
    {
        _next = next;

        var apiKey = configuration["Security:ApiKey"];

        if (apiKey is null ||
            apiKey.Length != 64 ||
            !apiKey.All(Uri.IsHexDigit))
        {
            throw new InvalidOperationException(
                "A valid API key must be configured.");
        }

        _expectedHash = SHA256.HashData(
            Encoding.UTF8.GetBytes(apiKey));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        if (!context.Request.Headers.TryGetValue(
                HeaderName, out var values) ||
            values.Count != 1 ||
            !IsValid(values[0]))
        {
            context.Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            context.Response.Headers["WWW-Authenticate"] =
                "ApiKey realm=\"CDIP\"";

            await context.Response.WriteAsJsonAsync(
                new
                {
                    title = "Unauthorized",
                    status = 401
                },
                context.RequestAborted);

            return;
        }

        await _next(context);
    }

    private bool IsValid(string? apiKey)
    {
        if (apiKey is null || apiKey.Length != 64)
        {
            return false;
        }

        var actualHash = SHA256.HashData(
            Encoding.UTF8.GetBytes(apiKey));

        return CryptographicOperations.FixedTimeEquals(
            _expectedHash,
            actualHash);
    }
}