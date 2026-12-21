using System.ComponentModel.DataAnnotations;

namespace OllamaApi.Options;

/// <summary>Settings for reaching the local Ollama server (section "Ollama").</summary>
public sealed class OllamaOptions
{
    public const string Section = "Ollama";

    /// <summary>Where Ollama listens. Default: http://localhost:11434.</summary>
    [Required, Url]
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Model used for chat and generate when a request names none.</summary>
    [Required]
    public string DefaultModel { get; set; } = "llama3.2";

    /// <summary>Model used for embeddings when a request names none.</summary>
    [Required]
    public string DefaultEmbeddingModel { get; set; } = "nomic-embed-text";

    /// <summary>Time limit for non-streaming calls. Local models on a CPU can be slow.</summary>
    [Range(1, 1440)]
    public int RequestTimeoutMinutes { get; set; } = 10;
}
