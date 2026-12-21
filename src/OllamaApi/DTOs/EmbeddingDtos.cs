using System.ComponentModel.DataAnnotations;

namespace OllamaApi.DTOs;

public sealed class EmbeddingRequest
{
    /// <summary>Embedding model, e.g. "nomic-embed-text". Uses the configured default when left out.</summary>
    public string? Model { get; init; }

    /// <summary>One or more texts to embed.</summary>
    [Required, MinLength(1)]
    public List<string> Input { get; init; } = [];

    public string? KeepAlive { get; init; }
}

/// <summary>One vector per input text, in the same order.</summary>
public sealed record EmbeddingResponse(string Model, float[][] Embeddings, int Dimensions, int PromptTokens);
