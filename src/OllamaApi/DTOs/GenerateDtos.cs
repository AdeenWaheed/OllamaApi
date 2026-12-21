using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace OllamaApi.DTOs;

public sealed class GenerateRequest
{
    /// <summary>Model name. Uses the configured default when left out.</summary>
    public string? Model { get; init; }

    [Required(AllowEmptyStrings = false)]
    public string Prompt { get; init; } = "";

    /// <summary>Optional system prompt that overrides the model's built-in one.</summary>
    public string? System { get; init; }

    public ModelOptions? Options { get; init; }

    /// <summary>"json" for JSON mode, or a JSON schema object for structured output.</summary>
    public JsonElement? Format { get; init; }

    public string? KeepAlive { get; init; }
}

public sealed record GenerateResponse(string Model, string Response, string? DoneReason, UsageStats Usage);
