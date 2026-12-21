using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using OllamaApi.Ollama;

namespace OllamaApi.Services;

/// <summary>Typed HttpClient for Ollama's REST API. BaseAddress and Timeout are set in Program.cs.</summary>
public sealed class OllamaClient(HttpClient http) : IOllamaClient
{
    /// <summary>Ollama uses snake_case JSON and ignores fields that are left out.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public Task<OllamaChatResponse> ChatAsync(OllamaChatRequest request, CancellationToken ct)
    {
        request.Stream = false;
        return SendForJsonAsync<OllamaChatResponse>(HttpMethod.Post, "api/chat", request, ct);
    }

    public IAsyncEnumerable<OllamaChatResponse> ChatStreamAsync(OllamaChatRequest request, CancellationToken ct)
    {
        request.Stream = true;
        return StreamAsync<OllamaChatResponse>(HttpMethod.Post, "api/chat", request, ct);
    }

    public Task<OllamaGenerateResponse> GenerateAsync(OllamaGenerateRequest request, CancellationToken ct)
    {
        request.Stream = false;
        return SendForJsonAsync<OllamaGenerateResponse>(HttpMethod.Post, "api/generate", request, ct);
    }

    public IAsyncEnumerable<OllamaGenerateResponse> GenerateStreamAsync(OllamaGenerateRequest request, CancellationToken ct)
    {
        request.Stream = true;
        return StreamAsync<OllamaGenerateResponse>(HttpMethod.Post, "api/generate", request, ct);
    }

    public Task<OllamaEmbedResponse> EmbedAsync(OllamaEmbedRequest request, CancellationToken ct) =>
        SendForJsonAsync<OllamaEmbedResponse>(HttpMethod.Post, "api/embed", request, ct);

    public Task<OllamaModelList> ListModelsAsync(CancellationToken ct) =>
        SendForJsonAsync<OllamaModelList>(HttpMethod.Get, "api/tags", null, ct);

    public Task<OllamaModelList> ListRunningModelsAsync(CancellationToken ct) =>
        SendForJsonAsync<OllamaModelList>(HttpMethod.Get, "api/ps", null, ct);

    public Task<OllamaShowResponse> ShowModelAsync(string model, CancellationToken ct) =>
        SendForJsonAsync<OllamaShowResponse>(HttpMethod.Post, "api/show", new OllamaModelRef { Model = model }, ct);

    public Task<OllamaPullProgress> PullModelAsync(string model, CancellationToken ct) =>
        SendForJsonAsync<OllamaPullProgress>(HttpMethod.Post, "api/pull", new OllamaPullRequest { Model = model, Stream = false }, ct);

    public IAsyncEnumerable<OllamaPullProgress> PullModelStreamAsync(string model, CancellationToken ct) =>
        StreamAsync<OllamaPullProgress>(HttpMethod.Post, "api/pull", new OllamaPullRequest { Model = model, Stream = true }, ct);

    public async Task DeleteModelAsync(string model, CancellationToken ct)
    {
        using var _ = await SendAsync(HttpMethod.Delete, "api/delete", new OllamaModelRef { Model = model },
            HttpCompletionOption.ResponseContentRead, ct);
    }

    public async Task<string> GetVersionAsync(CancellationToken ct)
    {
        var v = await SendForJsonAsync<OllamaVersion>(HttpMethod.Get, "api/version", null, ct);
        return v.Version ?? "unknown";
    }

    private async Task<T> SendForJsonAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, body, HttpCompletionOption.ResponseContentRead, ct);
        var result = await response.Content.ReadFromJsonAsync<T>(Json, ct);
        return result ?? throw new OllamaException(502, $"Ollama returned an empty response for {path}.");
    }

    /// <summary>Reads Ollama's NDJSON stream one line at a time and yields each parsed chunk as it arrives.</summary>
    private async IAsyncEnumerable<T> StreamAsync<T>(HttpMethod method, string path, object body,
        [EnumeratorCancellation] CancellationToken ct) where T : OllamaStreamItem
    {
        using var response = await SendAsync(method, path, body, HttpCompletionOption.ResponseHeadersRead, ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var item = JsonSerializer.Deserialize<T>(line, Json)
                       ?? throw new OllamaException(502, "Ollama sent an unreadable stream chunk.");
            if (item.Error is not null)
                throw new OllamaException(502, item.Error);

            yield return item;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body,
        HttpCompletionOption completion, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, completion, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new OllamaException(503,
                $"Ollama is not reachable at {http.BaseAddress}. Make sure it is running (start it with 'ollama serve').", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new OllamaException(504,
                $"Ollama did not answer within {http.Timeout.TotalMinutes:0} minutes. Try the streaming endpoint or a smaller model.", ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            var message = await ReadErrorAsync(response, ct);
            var status = (int)response.StatusCode >= 500 ? (int)HttpStatusCode.BadGateway : (int)response.StatusCode;
            throw new OllamaException(status, message);
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        try
        {
            var error = JsonSerializer.Deserialize<OllamaError>(text, Json)?.Error;
            if (!string.IsNullOrWhiteSpace(error)) return error;
        }
        catch (JsonException)
        {
            // Not JSON; fall through to the raw text.
        }

        return string.IsNullOrWhiteSpace(text)
            ? $"Ollama returned {(int)response.StatusCode} {response.ReasonPhrase}."
            : text.Trim();
    }
}
