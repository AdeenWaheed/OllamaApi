using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApi.DTOs;
using OllamaApi.Options;
using OllamaApi.Services;

namespace OllamaApi.Controllers;

[ApiController]
[Route("api/v1/generate")]
[Produces("application/json")]
public sealed class GenerateController(IOllamaClient ollama, IOptions<OllamaOptions> options, ILogger<GenerateController> logger)
    : ControllerBase
{
    /// <summary>Complete a single prompt (no chat history) and get the whole answer at once.</summary>
    [HttpPost]
    [ProducesResponseType<GenerateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<GenerateResponse> Generate(GenerateRequest request, CancellationToken ct)
    {
        var result = await ollama.GenerateAsync(request.ToOllama(ModelOrDefault(request.Model)), ct);
        return result.ToDto();
    }

    /// <summary>Complete a single prompt and receive the answer token by token as Server-Sent Events.</summary>
    /// <remarks>Same event format as POST /api/v1/chat/stream.</remarks>
    [HttpPost("stream")]
    [Produces("text/event-stream")]
    [ProducesResponseType<StreamChunk>(StatusCodes.Status200OK, "text/event-stream")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IResult> GenerateStream(GenerateRequest request, CancellationToken ct) =>
        SseStream.CreateAsync(
            ollama.GenerateStreamAsync(request.ToOllama(ModelOrDefault(request.Model)), ct),
            chunk => chunk.ToChunk(), logger, ct);

    private string ModelOrDefault(string? model) =>
        string.IsNullOrWhiteSpace(model) ? options.Value.DefaultModel : model.Trim();
}
