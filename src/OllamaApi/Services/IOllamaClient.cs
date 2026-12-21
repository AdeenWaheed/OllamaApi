using OllamaApi.Ollama;

namespace OllamaApi.Services;

/// <summary>Talks to the local Ollama server. Every method throws <see cref="OllamaException"/> on failure.</summary>
public interface IOllamaClient
{
    Task<OllamaChatResponse> ChatAsync(OllamaChatRequest request, CancellationToken ct);
    IAsyncEnumerable<OllamaChatResponse> ChatStreamAsync(OllamaChatRequest request, CancellationToken ct);

    Task<OllamaGenerateResponse> GenerateAsync(OllamaGenerateRequest request, CancellationToken ct);
    IAsyncEnumerable<OllamaGenerateResponse> GenerateStreamAsync(OllamaGenerateRequest request, CancellationToken ct);

    Task<OllamaEmbedResponse> EmbedAsync(OllamaEmbedRequest request, CancellationToken ct);

    Task<OllamaModelList> ListModelsAsync(CancellationToken ct);
    Task<OllamaModelList> ListRunningModelsAsync(CancellationToken ct);
    Task<OllamaShowResponse> ShowModelAsync(string model, CancellationToken ct);
    Task<OllamaPullProgress> PullModelAsync(string model, CancellationToken ct);
    IAsyncEnumerable<OllamaPullProgress> PullModelStreamAsync(string model, CancellationToken ct);
    Task DeleteModelAsync(string model, CancellationToken ct);

    Task<string> GetVersionAsync(CancellationToken ct);
}
