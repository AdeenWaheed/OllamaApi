using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApi.Options;

namespace OllamaApi.Middleware;

/// <summary>
/// Requires a valid X-Api-Key header on every /api request. /health and /swagger stay open.
/// Fails closed: with no keys configured, every /api request is refused.
/// </summary>
public sealed class ApiKeyMiddleware(RequestDelegate next, IOptionsMonitor<AuthOptions> options, IProblemDetailsService problems)
{
    public const string HeaderName = "X-Api-Key";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var provided = context.Request.Headers[HeaderName].ToString();
        if (IsValid(provided, options.CurrentValue.ApiKeys))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = $"ApiKey header=\"{HeaderName}\"";
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = string.IsNullOrEmpty(provided)
                    ? $"Send your API key in the {HeaderName} header."
                    : "The API key is not valid.",
            },
        });
    }

    /// <summary>Compares in constant time against every configured key.</summary>
    private static bool IsValid(string provided, string[] keys)
    {
        if (string.IsNullOrEmpty(provided)) return false;

        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var match = false;
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key)) continue;
            match |= CryptographicOperations.FixedTimeEquals(providedBytes, Encoding.UTF8.GetBytes(key));
        }
        return match;
    }
}
