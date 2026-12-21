using System.Net;
using static OllamaApi.Tests.FakeOllamaHandler;

namespace OllamaApi.Tests;

public sealed class AuthTests
{
    private const string ModelsJson = """{"models":[]}""";

    [Fact]
    public async Task Missing_key_returns_401()
    {
        using var factory = new ApiFactory();
        factory.Ollama.Respond = _ => Json(ModelsJson);

        var response = await factory.CreateClient().GetAsync("/api/v1/models");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("X-Api-Key", response.Headers.WwwAuthenticate.ToString());
        Assert.Empty(factory.Ollama.Calls);
    }

    [Fact]
    public async Task Wrong_key_returns_401()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "wrong-key");

        var response = await client.GetAsync("/api/v1/models");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Correct_key_is_accepted()
    {
        using var factory = new ApiFactory();
        factory.Ollama.Respond = _ => Json(ModelsJson);

        var response = await factory.CreateAuthedClient().GetAsync("/api/v1/models");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task No_configured_key_refuses_everything()
    {
        using var factory = new ApiFactory(apiKey: null);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "");

        var response = await client.GetAsync("/api/v1/models");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_needs_no_key()
    {
        using var factory = new ApiFactory();
        factory.Ollama.Respond = _ => Json("""{"version":"0.13.5"}""");

        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
