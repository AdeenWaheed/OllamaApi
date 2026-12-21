using System.Text.Json;

namespace OllamaApi.Ollama;

// Shapes Ollama's own HTTP API sends and receives (https://github.com/ollama/ollama/blob/main/docs/api.md).
// They are serialized with snake_case names (see OllamaClient.Json), and are kept apart
// from the public DTOs so Ollama changes don't leak into this API's contract.

/// <summary>Base for items in an NDJSON stream; Ollama reports mid-stream failures as {"error": "..."}.</summary>
public abstract class OllamaStreamItem
{
    public string? Error { get; set; }
}

public sealed class OllamaModelOptions
{
    public double? Temperature { get; set; }
    public double? TopP { get; set; }
    public int? TopK { get; set; }
    public int? NumCtx { get; set; }
    public int? NumPredict { get; set; }
    public int? Seed { get; set; }
    public List<string>? Stop { get; set; }
}

public sealed class OllamaMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}

public sealed class OllamaChatRequest
{
    public string Model { get; set; } = "";
    public List<OllamaMessage> Messages { get; set; } = [];
    public bool Stream { get; set; }
    public JsonElement? Format { get; set; }
    public OllamaModelOptions? Options { get; set; }
    public string? KeepAlive { get; set; }
}

public sealed class OllamaGenerateRequest
{
    public string Model { get; set; } = "";
    public string Prompt { get; set; } = "";
    public string? System { get; set; }
    public bool Stream { get; set; }
    public JsonElement? Format { get; set; }
    public OllamaModelOptions? Options { get; set; }
    public string? KeepAlive { get; set; }
}

/// <summary>Fields shared by chat and generate responses (durations are in nanoseconds).</summary>
public abstract class OllamaCompletion : OllamaStreamItem
{
    public string Model { get; set; } = "";
    public DateTimeOffset? CreatedAt { get; set; }
    public bool Done { get; set; }
    public string? DoneReason { get; set; }
    public long? TotalDuration { get; set; }
    public long? LoadDuration { get; set; }
    public int? PromptEvalCount { get; set; }
    public long? PromptEvalDuration { get; set; }
    public int? EvalCount { get; set; }
    public long? EvalDuration { get; set; }
}

public sealed class OllamaChatResponse : OllamaCompletion
{
    public OllamaMessage? Message { get; set; }
}

public sealed class OllamaGenerateResponse : OllamaCompletion
{
    public string? Response { get; set; }
}

public sealed class OllamaEmbedRequest
{
    public string Model { get; set; } = "";
    public List<string> Input { get; set; } = [];
    public string? KeepAlive { get; set; }
}

public sealed class OllamaEmbedResponse
{
    public string Model { get; set; } = "";
    public float[][] Embeddings { get; set; } = [];
    public int? PromptEvalCount { get; set; }
}

public sealed class OllamaModelDetails
{
    public string? ParentModel { get; set; }
    public string? Format { get; set; }
    public string? Family { get; set; }
    public List<string>? Families { get; set; }
    public string? ParameterSize { get; set; }
    public string? QuantizationLevel { get; set; }
}

/// <summary>An entry from /api/tags (installed) or /api/ps (running).</summary>
public sealed class OllamaModelEntry
{
    public string Name { get; set; } = "";
    public string? Model { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
    public long Size { get; set; }
    public string? Digest { get; set; }
    public OllamaModelDetails? Details { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public long? SizeVram { get; set; }
}

public sealed class OllamaModelList
{
    public List<OllamaModelEntry> Models { get; set; } = [];
}

public sealed class OllamaModelRef
{
    public string Model { get; set; } = "";
}

public sealed class OllamaShowResponse
{
    public string? Modelfile { get; set; }
    public string? Parameters { get; set; }
    public string? Template { get; set; }
    public string? License { get; set; }
    public OllamaModelDetails? Details { get; set; }
    public JsonElement? ModelInfo { get; set; }
    public List<string>? Capabilities { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
}

public sealed class OllamaPullRequest
{
    public string Model { get; set; } = "";
    public bool Stream { get; set; }
}

public sealed class OllamaPullProgress : OllamaStreamItem
{
    public string? Status { get; set; }
    public string? Digest { get; set; }
    public long? Total { get; set; }
    public long? Completed { get; set; }
}

public sealed class OllamaVersion
{
    public string? Version { get; set; }
}

public sealed class OllamaError
{
    public string? Error { get; set; }
}
