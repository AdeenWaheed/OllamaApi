using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApi.DTOs;
using OllamaApi.Options;
using OllamaApi.Services;

namespace OllamaApi.Controllers;

[ApiController]
[Route("api/v1/embeddings")]
[Produces("application/json")]
public sealed class EmbeddingsController(IOllamaClient ollama, IOptions<OllamaOptions> options) : ControllerBase
{
    /// <summary>Get a vector embedding for each input text (for search, similarity, RAG).</summary>
    [HttpPost]
    [ProducesResponseType<EmbeddingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<EmbeddingResponse> Embed(EmbeddingRequest request, CancellationToken ct)
    {
        var model = string.IsNullOrWhiteSpace(request.Model) ? options.Value.DefaultEmbeddingModel : request.Model.Trim();
        var result = await ollama.EmbedAsync(request.ToOllama(model), ct);
        return result.ToDto();
    }
}
