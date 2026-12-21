using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApi.DTOs;
using OllamaApi.Options;
using OllamaApi.Services;

namespace OllamaApi.Controllers;

[ApiController]
[Route("api/v1/chat")]
[Produces("application/json")]
public sealed class ChatController(IOllamaClient ollama, IOptions<OllamaOptions> options, ILogger<ChatController> logger)
    : ControllerBase
{
    /// <summary>Chat with a model and get the whole answer at once.</summary>
    [HttpPost]
    [ProducesResponseType<ChatResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ChatResponse> Chat(ChatRequest request, CancellationToken ct)
    {
        var result = await ollama.ChatAsync(request.ToOllama(ModelOrDefault(request.Model)), ct);
        return result.ToDto();
    }

    /// <summary>Chat with a model and receive the answer token by token as Server-Sent Events.</summary>
    /// <remarks>
    /// Each event's data is a StreamChunk. The last one has done=true and usage.
    /// If the stream fails midway, a final event named "error" carries { "error": "..." }.
    /// </remarks>
    [HttpPost("stream")]
    [Produces("text/event-stream")]
    [ProducesResponseType<StreamChunk>(StatusCodes.Status200OK, "text/event-stream")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IResult> ChatStream(ChatRequest request, CancellationToken ct) =>
        SseStream.CreateAsync(
            ollama.ChatStreamAsync(request.ToOllama(ModelOrDefault(request.Model)), ct),
            chunk => chunk.ToChunk(), logger, ct);

    private string ModelOrDefault(string? model) =>
        string.IsNullOrWhiteSpace(model) ? options.Value.DefaultModel : model.Trim();
}
