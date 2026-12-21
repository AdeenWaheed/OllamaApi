using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static OllamaApi.Tests.FakeOllamaHandler;

namespace OllamaApi.Tests;

public sealed class ChatEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ChatEndpointTests() => _client = _factory.CreateAuthedClient();

    public void Dispose() => _factory.Dispose();

    private static object HelloChat(string? model = null) => new
    {
        model,
        messages = new[] { new { role = "user", content = "Hi" } },
    };

    [Fact]
    public async Task Chat_returns_answer_and_usage()
    {
        _factory.Ollama.Respond = _ => Json("""
            {"model":"llama3.2","created_at":"2026-12-19T10:20:30.123456789-08:00",
             "message":{"role":"assistant","content":"Hello there!"},
             "done":true,"done_reason":"stop",
             "total_duration":2500000000,"prompt_eval_count":12,"eval_count":40,"eval_duration":2000000000}
            """);

        var response = await _client.PostAsJsonAsync("/api/v1/chat", HelloChat());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Hello there!", body.GetProperty("message").GetProperty("content").GetString());
        Assert.Equal("stop", body.GetProperty("doneReason").GetString());
        var usage = body.GetProperty("usage");
        Assert.Equal(12, usage.GetProperty("promptTokens").GetInt32());
        Assert.Equal(40, usage.GetProperty("completionTokens").GetInt32());
        Assert.Equal(2500, usage.GetProperty("totalDurationMs").GetDouble());
        Assert.Equal(20, usage.GetProperty("tokensPerSecond").GetDouble());

        var sent = Assert.Single(_factory.Ollama.Calls);
        Assert.Equal("/api/chat", sent.Path);
        Assert.False(sent.Json.GetProperty("stream").GetBoolean());
        Assert.Equal("llama3.2", sent.Json.GetProperty("model").GetString()); // configured default
    }

    [Fact]
    public async Task Chat_passes_model_and_options_in_ollama_format()
    {
        _factory.Ollama.Respond = _ => Json("""{"model":"qwen2.5:0.5b","message":{"role":"assistant","content":"ok"},"done":true}""");

        await _client.PostAsJsonAsync("/api/v1/chat", new
        {
            model = "qwen2.5:0.5b",
            messages = new[] { new { role = "system", content = "Be brief" }, new { role = "user", content = "Hi" } },
            options = new { temperature = 0.2, topP = 0.9, numCtx = 4096 },
            format = "json",
        });

        var sent = Assert.Single(_factory.Ollama.Calls).Json;
        Assert.Equal("qwen2.5:0.5b", sent.GetProperty("model").GetString());
        Assert.Equal(2, sent.GetProperty("messages").GetArrayLength());
        Assert.Equal(0.2, sent.GetProperty("options").GetProperty("temperature").GetDouble());
        Assert.Equal(0.9, sent.GetProperty("options").GetProperty("top_p").GetDouble());
        Assert.Equal(4096, sent.GetProperty("options").GetProperty("num_ctx").GetInt32());
        Assert.False(sent.GetProperty("options").TryGetProperty("seed", out _)); // unset options are left out
        Assert.Equal("json", sent.GetProperty("format").GetString());
    }

    [Fact]
    public async Task ChatStream_sends_each_chunk_as_an_sse_event()
    {
        _factory.Ollama.Respond = _ => NdJson(
            """{"model":"llama3.2","message":{"role":"assistant","content":"Hel"},"done":false}""",
            """{"model":"llama3.2","message":{"role":"assistant","content":"lo"},"done":false}""",
            """{"model":"llama3.2","message":{"role":"assistant","content":""},"done":true,"done_reason":"stop","prompt_eval_count":5,"eval_count":2,"eval_duration":1000000000}""");

        var response = await _client.PostAsJsonAsync("/api/v1/chat/stream", HelloChat());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        var events = SseParser.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(3, events.Count);
        Assert.Equal("Hel", events[0].Data.GetProperty("content").GetString());
        Assert.Equal("lo", events[1].Data.GetProperty("content").GetString());
        Assert.True(events[2].Data.GetProperty("done").GetBoolean());
        Assert.Equal(2, events[2].Data.GetProperty("usage").GetProperty("completionTokens").GetInt32());
        Assert.True(Assert.Single(_factory.Ollama.Calls).Json.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task ChatStream_failure_after_start_ends_with_error_event()
    {
        _factory.Ollama.Respond = _ => NdJson(
            """{"model":"llama3.2","message":{"role":"assistant","content":"Hel"},"done":false}""",
            """{"error":"model runner crashed"}""");

        var response = await _client.PostAsJsonAsync("/api/v1/chat/stream", HelloChat());

        var events = SseParser.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, events.Count);
        Assert.Equal("error", events[1].Event);
        Assert.Equal("model runner crashed", events[1].Data.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("/api/v1/chat")]
    [InlineData("/api/v1/chat/stream")]
    public async Task Unknown_model_returns_404_problem_with_pull_hint(string url)
    {
        _factory.Ollama.Respond = _ => Json("""{"error":"model 'nope' not found"}""", HttpStatusCode.NotFound);

        var response = await _client.PostAsJsonAsync(url, HelloChat("nope"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var detail = problem.GetProperty("detail").GetString();
        Assert.Contains("model 'nope' not found", detail);
        Assert.Contains("/api/v1/models/pull", detail);
    }

    [Theory]
    [InlineData("/api/v1/chat")]
    [InlineData("/api/v1/chat/stream")]
    public async Task Ollama_down_returns_503(string url)
    {
        _factory.Ollama.Respond = _ => throw new HttpRequestException("Connection refused");

        var response = await _client.PostAsJsonAsync(url, HelloChat());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("not reachable", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Ollama_server_error_returns_502()
    {
        _factory.Ollama.Respond = _ => Json("""{"error":"out of memory"}""", HttpStatusCode.InternalServerError);

        var response = await _client.PostAsJsonAsync("/api/v1/chat", HelloChat());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_body_returns_400_without_calling_ollama()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/chat", new
        {
            messages = new[] { new { role = "robot", content = "Hi" } },
        });
        var empty = await _client.PostAsJsonAsync("/api/v1/chat", new { messages = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Empty(_factory.Ollama.Calls);
    }
}
