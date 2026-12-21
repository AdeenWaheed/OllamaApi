using System.Net.ServerSentEvents;
using OllamaApi.DTOs;

namespace OllamaApi.Services;

/// <summary>Turns an Ollama stream into a Server-Sent Events result.</summary>
public static class SseStream
{
    /// <summary>
    /// Waits for the first chunk before answering. A failure that happens before any output
    /// (model not found, Ollama down) therefore still gets a proper status code and ProblemDetails.
    /// A failure after streaming has started is sent as a final SSE event named "error".
    /// </summary>
    public static async Task<IResult> CreateAsync<TSource>(
        IAsyncEnumerable<TSource> source, Func<TSource, object> map, ILogger logger, CancellationToken ct)
    {
        var enumerator = source.GetAsyncEnumerator(ct);
        bool hasFirst;
        try
        {
            hasFirst = await enumerator.MoveNextAsync();
        }
        catch
        {
            await enumerator.DisposeAsync();
            throw;
        }

        return TypedResults.ServerSentEvents(Continue(enumerator, hasFirst, map, logger));
    }

    private static async IAsyncEnumerable<SseItem<object>> Continue<TSource>(
        IAsyncEnumerator<TSource> enumerator, bool hasCurrent, Func<TSource, object> map, ILogger logger)
    {
        try
        {
            while (hasCurrent)
            {
                yield return new SseItem<object>(map(enumerator.Current));

                string? error = null;
                try
                {
                    hasCurrent = await enumerator.MoveNextAsync();
                }
                catch (OllamaException ex)
                {
                    logger.LogWarning(ex, "Ollama stream failed after it started");
                    error = ex.Message;
                    hasCurrent = false;
                }

                if (error is not null)
                    yield return new SseItem<object>(new StreamError(error), "error");
            }
        }
        finally
        {
            await enumerator.DisposeAsync();
        }
    }
}
