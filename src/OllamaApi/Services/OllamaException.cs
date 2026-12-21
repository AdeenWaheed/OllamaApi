namespace OllamaApi.Services;

/// <summary>
/// A failed call to Ollama. <see cref="StatusCode"/> is the status this API should answer with:
/// Ollama's 4xx codes pass through, its 5xx become 502, 503 means unreachable and 504 means timed out.
/// </summary>
public class OllamaException(int statusCode, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public int StatusCode { get; } = statusCode;
}
