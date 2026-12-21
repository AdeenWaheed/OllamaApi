using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OllamaApi.Services;

namespace OllamaApi.Middleware;

/// <summary>Turns exceptions into ProblemDetails responses.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // The caller hung up; there is nobody to answer.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
            return true;

        ProblemDetails problem;
        if (exception is OllamaException ollama)
        {
            problem = new ProblemDetails
            {
                Status = ollama.StatusCode,
                Title = TitleFor(ollama.StatusCode),
                Detail = ollama.StatusCode == StatusCodes.Status404NotFound
                    ? $"{ollama.Message}. Pull it first with POST /api/v1/models/pull, or check GET /api/v1/models."
                    : ollama.Message,
            };
            if (ollama.StatusCode >= 500)
                logger.LogWarning(exception, "Ollama call failed with {Status}", ollama.StatusCode);
        }
        else
        {
            logger.LogError(exception, "Unhandled error");
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Unexpected error",
                Detail = "An unexpected error occurred.",
            };
        }

        context.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private static string TitleFor(int status) => status switch
    {
        400 => "Bad request",
        404 => "Model not found",
        502 => "Ollama error",
        503 => "Ollama unavailable",
        504 => "Ollama timed out",
        _ => "Request failed",
    };
}
