using System.ComponentModel.DataAnnotations;

namespace OllamaApi.DTOs;

/// <summary>Optional sampling settings. Anything left out uses the model's own default.</summary>
public sealed class ModelOptions
{
    /// <summary>Randomness, 0 (focused) to 2 (creative).</summary>
    [Range(0, 2)] public double? Temperature { get; init; }

    /// <summary>Nucleus sampling cutoff, 0 to 1.</summary>
    [Range(0, 1)] public double? TopP { get; init; }

    [Range(1, 1000)] public int? TopK { get; init; }

    /// <summary>Context window size in tokens.</summary>
    [Range(256, 1_048_576)] public int? NumCtx { get; init; }

    /// <summary>Maximum tokens to generate (-1 = no limit).</summary>
    [Range(-1, 1_048_576)] public int? NumPredict { get; init; }

    /// <summary>Fixed seed for repeatable output.</summary>
    public int? Seed { get; init; }

    /// <summary>Stop generating when any of these strings appears.</summary>
    public List<string>? Stop { get; init; }
}

/// <summary>Token counts and timing reported by Ollama when an answer finishes.</summary>
public sealed record UsageStats(
    int PromptTokens,
    int CompletionTokens,
    double TotalDurationMs,
    double? TokensPerSecond);

/// <summary>One Server-Sent Event from a streaming chat or generate call.</summary>
/// <param name="Content">The next piece of text (may be empty on the final event).</param>
/// <param name="Done">True on the last event.</param>
/// <param name="DoneReason">Why generation stopped, on the last event (e.g. "stop", "length").</param>
/// <param name="Usage">Token counts and timing, on the last event only.</param>
public sealed record StreamChunk(string Content, bool Done, string? DoneReason, UsageStats? Usage);

/// <summary>Sent as an SSE event named "error" when a stream fails after it has started.</summary>
public sealed record StreamError(string Error);
