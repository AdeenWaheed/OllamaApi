using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OllamaApi.Services;

namespace OllamaApi.Tests;

/// <summary>Hosts the API in memory, with <see cref="FakeOllamaHandler"/> in place of the real Ollama.</summary>
public sealed class ApiFactory(string? apiKey = ApiFactory.TestKey) : WebApplicationFactory<Program>
{
    public const string TestKey = "test-key-123";

    public FakeOllamaHandler Ollama { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development", so the developer's real key in appsettings.Development.json is not loaded.
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>();
            if (apiKey is not null) settings["Auth:ApiKeys:0"] = apiKey;
            config.AddInMemoryCollection(settings);
        });
        builder.ConfigureTestServices(services =>
            services.AddHttpClient<IOllamaClient, OllamaClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Ollama));
    }

    public HttpClient CreateAuthedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", TestKey);
        return client;
    }
}
