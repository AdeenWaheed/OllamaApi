using OllamaApi.DTOs;
using OllamaApi.Ollama;

namespace OllamaApi.Services;

/// <summary>Converts between this API's DTOs and Ollama's wire models.</summary>
public static class OllamaMappers
{
    public static OllamaChatRequest ToOllama(this ChatRequest r, string model) => new()
    {
        Model = model,
        Messages = r.Messages.Select(m => new OllamaMessage { Role = m.Role, Content = m.Content }).ToList(),
        Format = r.Format,
        Options = r.Options?.ToOllama(),
        KeepAlive = r.KeepAlive,
    };

    public static OllamaGenerateRequest ToOllama(this GenerateRequest r, string model) => new()
    {
        Model = model,
        Prompt = r.Prompt,
        System = r.System,
        Format = r.Format,
        Options = r.Options?.ToOllama(),
        KeepAlive = r.KeepAlive,
    };

    public static OllamaEmbedRequest ToOllama(this EmbeddingRequest r, string model) => new()
    {
        Model = model,
        Input = r.Input,
        KeepAlive = r.KeepAlive,
    };

    public static OllamaModelOptions ToOllama(this ModelOptions o) => new()
    {
        Temperature = o.Temperature,
        TopP = o.TopP,
        TopK = o.TopK,
        NumCtx = o.NumCtx,
        NumPredict = o.NumPredict,
        Seed = o.Seed,
        Stop = o.Stop,
    };

    public static UsageStats ToUsage(this OllamaCompletion c)
    {
        double? tokensPerSecond = c is { EvalCount: > 0, EvalDuration: > 0 }
            ? Math.Round(c.EvalCount.Value / (c.EvalDuration.Value / 1e9), 2)
            : null;
        return new UsageStats(
            c.PromptEvalCount ?? 0,
            c.EvalCount ?? 0,
            Math.Round((c.TotalDuration ?? 0) / 1e6, 1),
            tokensPerSecond);
    }

    public static ChatResponse ToDto(this OllamaChatResponse c) => new(
        c.Model,
        new ChatMessage { Role = c.Message?.Role ?? "assistant", Content = c.Message?.Content ?? "" },
        c.DoneReason,
        c.ToUsage());

    public static GenerateResponse ToDto(this OllamaGenerateResponse g) =>
        new(g.Model, g.Response ?? "", g.DoneReason, g.ToUsage());

    public static StreamChunk ToChunk(this OllamaChatResponse c) =>
        Chunk(c.Message?.Content ?? "", c);

    public static StreamChunk ToChunk(this OllamaGenerateResponse g) =>
        Chunk(g.Response ?? "", g);

    private static StreamChunk Chunk(string content, OllamaCompletion c) =>
        c.Done
            ? new StreamChunk(content, true, c.DoneReason, c.ToUsage())
            : new StreamChunk(content, false, null, null);

    public static EmbeddingResponse ToDto(this OllamaEmbedResponse e) => new(
        e.Model,
        e.Embeddings,
        e.Embeddings.Length > 0 ? e.Embeddings[0].Length : 0,
        e.PromptEvalCount ?? 0);

    public static ModelSummary ToSummary(this OllamaModelEntry m) => new(
        m.Name,
        m.Size,
        m.Details?.Family,
        m.Details?.ParameterSize,
        m.Details?.QuantizationLevel,
        m.ModifiedAt,
        m.Digest);

    public static RunningModel ToRunning(this OllamaModelEntry m) => new(
        m.Name,
        m.Size,
        m.SizeVram,
        m.Details?.ParameterSize,
        m.Details?.QuantizationLevel,
        m.ExpiresAt);

    public static ModelDetails ToDto(this OllamaShowResponse s, string name) => new(
        name,
        s.Details?.Family,
        s.Details?.ParameterSize,
        s.Details?.QuantizationLevel,
        s.Capabilities ?? [],
        s.Parameters,
        s.Template,
        s.License,
        s.ModifiedAt,
        s.ModelInfo);

    public static PullProgress ToDto(this OllamaPullProgress p)
    {
        double? percent = p is { Total: > 0, Completed: not null }
            ? Math.Round(p.Completed.Value * 100.0 / p.Total.Value, 1)
            : null;
        return new PullProgress(p.Status ?? "", p.Digest, p.Total, p.Completed, percent);
    }
}
