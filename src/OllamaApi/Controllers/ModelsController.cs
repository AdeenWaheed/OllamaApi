using Microsoft.AspNetCore.Mvc;
using OllamaApi.DTOs;
using OllamaApi.Services;

namespace OllamaApi.Controllers;

[ApiController]
[Route("api/v1/models")]
[Produces("application/json")]
public sealed class ModelsController(IOllamaClient ollama, ILogger<ModelsController> logger) : ControllerBase
{
    /// <summary>List the models installed locally.</summary>
    [HttpGet]
    public async Task<IEnumerable<ModelSummary>> List(CancellationToken ct)
    {
        var result = await ollama.ListModelsAsync(ct);
        return result.Models.Select(m => m.ToSummary());
    }

    /// <summary>List the models currently loaded in memory.</summary>
    [HttpGet("running")]
    public async Task<IEnumerable<RunningModel>> Running(CancellationToken ct)
    {
        var result = await ollama.ListRunningModelsAsync(ct);
        return result.Models.Select(m => m.ToRunning());
    }

    /// <summary>Show details for one model. Names may contain ':' and '/', e.g. llama3.2:latest.</summary>
    [HttpGet("{**name}")]
    [ProducesResponseType<ModelDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ModelDetails> Show(string name, CancellationToken ct)
    {
        var result = await ollama.ShowModelAsync(name, ct);
        return result.ToDto(name);
    }

    /// <summary>Download a model and wait until it finishes. For big models, use /models/pull/stream.</summary>
    [HttpPost("pull")]
    [ProducesResponseType<PullResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<PullResult> Pull(PullModelRequest request, CancellationToken ct)
    {
        var result = await ollama.PullModelAsync(request.Name.Trim(), ct);
        return new PullResult(request.Name.Trim(), result.Status ?? "success");
    }

    /// <summary>Download a model and receive progress as Server-Sent Events.</summary>
    [HttpPost("pull/stream")]
    [Produces("text/event-stream")]
    [ProducesResponseType<PullProgress>(StatusCodes.Status200OK, "text/event-stream")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IResult> PullStream(PullModelRequest request, CancellationToken ct) =>
        SseStream.CreateAsync(ollama.PullModelStreamAsync(request.Name.Trim(), ct), p => p.ToDto(), logger, ct);

    /// <summary>Delete a locally installed model.</summary>
    [HttpDelete("{**name}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string name, CancellationToken ct)
    {
        await ollama.DeleteModelAsync(name, ct);
        return NoContent();
    }
}
