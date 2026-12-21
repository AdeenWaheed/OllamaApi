using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OllamaApi.DTOs;
using OllamaApi.Options;
using OllamaApi.Services;

namespace OllamaApi.Controllers;

[ApiController]
[Route("health")]
[Produces("application/json")]
public sealed class HealthController(IOllamaClient ollama, IOptions<OllamaOptions> options) : ControllerBase
{
    /// <summary>Check that this API and Ollama are both up. No API key needed.</summary>
    [HttpGet]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var url = options.Value.BaseUrl;
        try
        {
            var version = await ollama.GetVersionAsync(ct);
            return Ok(new HealthResponse("ok", version, url, null));
        }
        catch (OllamaException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new HealthResponse("ollama_unavailable", null, url, ex.Message));
        }
    }
}
