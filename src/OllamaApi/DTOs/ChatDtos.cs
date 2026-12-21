using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace OllamaApi.DTOs;

public sealed class ChatMessage
{
    /// <summary>system, user, assistant or tool.</summary>
    [Required, RegularExpression("^(system|user|assistant|tool)$",
        ErrorMessage = "Role must be system, user, assistant or tool.")]
    public string Role { get; init; } = "";

    [Required(AllowEmptyStrings = true)]
    public string Content { get; init; } = "";
}

public sealed class ChatRequest
{
    /// <summary>Model name, e.g. "llama3.2". Uses the configured default when left out.</summary>
    public string? Model { get; init; }

    /// <summary>The conversation so far, oldest first.</summary>
    [Required, MinLength(1)]
    public List<ChatMessage> Messages { get; init; } = [];

    public ModelOptions? Options { get; init; }

    /// <summary>"json" for JSON mode, or a JSON schema object for structured output.</summary>
    public JsonElement? Format { get; init; }

    /// <summary>How long Ollama keeps the model in memory afterwards, e.g. "5m", "1h", "0".</summary>
    public string? KeepAlive { get; init; }
}

public sealed record ChatResponse(string Model, ChatMessage Message, string? DoneReason, UsageStats Usage);
