using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace OllamaApi.DTOs;

public sealed record ModelSummary(
    string Name,
    long SizeBytes,
    string? Family,
    string? ParameterSize,
    string? QuantizationLevel,
    DateTimeOffset? ModifiedAt,
    string? Digest);

public sealed record RunningModel(
    string Name,
    long SizeBytes,
    long? SizeVramBytes,
    string? ParameterSize,
    string? QuantizationLevel,
    DateTimeOffset? ExpiresAt);

public sealed record ModelDetails(
    string Name,
    string? Family,
    string? ParameterSize,
    string? QuantizationLevel,
    IReadOnlyList<string> Capabilities,
    string? Parameters,
    string? Template,
    string? License,
    DateTimeOffset? ModifiedAt,
    JsonElement? ModelInfo);

public sealed class PullModelRequest
{
    /// <summary>Model to download, e.g. "llama3.2" or "qwen2.5:0.5b".</summary>
    [Required(AllowEmptyStrings = false)]
    public string Name { get; init; } = "";
}

public sealed record PullResult(string Name, string Status);

/// <summary>Download progress event. Percent is set while a layer is downloading.</summary>
public sealed record PullProgress(string Status, string? Digest, long? TotalBytes, long? CompletedBytes, double? Percent);

public sealed record HealthResponse(string Status, string? OllamaVersion, string OllamaUrl, string? Error);
