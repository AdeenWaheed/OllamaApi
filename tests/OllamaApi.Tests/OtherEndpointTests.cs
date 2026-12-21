using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static OllamaApi.Tests.FakeOllamaHandler;

namespace OllamaApi.Tests;

public sealed class OtherEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public OtherEndpointTests() => _client = _factory.CreateAuthedClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Generate_returns_response_and_sends_system_prompt()
    {
        _factory.Ollama.Respond = _ => Json("""{"model":"llama3.2","response":"Paris.","done":true,"done_reason":"stop","eval_count":2}""");

        var response = await _client.PostAsJsonAsync("/api/v1/generate",
            new { prompt = "Capital of France?", system = "Answer in one word." });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Paris.", body.GetProperty("response").GetString());
        var sent = Assert.Single(_factory.Ollama.Calls);
        Assert.Equal("/api/generate", sent.Path);
        Assert.Equal("Answer in one word.", sent.Json.GetProperty("system").GetString());
        Assert.False(sent.Json.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task GenerateStream_sends_sse_events()
    {
        _factory.Ollama.Respond = _ => NdJson(
            """{"model":"llama3.2","response":"Par","done":false}""",
            """{"model":"llama3.2","response":"is","done":true,"done_reason":"stop"}""");

        var response = await _client.PostAsJsonAsync("/api/v1/generate/stream", new { prompt = "Capital of France?" });

        var events = SseParser.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(["Par", "is"], events.Select(e => e.Data.GetProperty("content").GetString()));
    }

    [Fact]
    public async Task Embeddings_use_default_embedding_model()
    {
        _factory.Ollama.Respond = _ => Json("""{"model":"nomic-embed-text","embeddings":[[0.1,0.2,0.3],[0.4,0.5,0.6]],"prompt_eval_count":4}""");

        var response = await _client.PostAsJsonAsync("/api/v1/embeddings", new { input = new[] { "a", "b" } });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("embeddings").GetArrayLength());
        Assert.Equal(3, body.GetProperty("dimensions").GetInt32());
        var sent = Assert.Single(_factory.Ollama.Calls);
        Assert.Equal("/api/embed", sent.Path);
        Assert.Equal("nomic-embed-text", sent.Json.GetProperty("model").GetString());
    }

    [Fact]
    public async Task Models_list_maps_ollama_tags()
    {
        _factory.Ollama.Respond = _ => Json("""
            {"models":[{"name":"llama3.2:latest","model":"llama3.2:latest","modified_at":"2026-12-19T10:20:30.123456789-08:00",
              "size":2019393189,"digest":"a80c4f17acd5",
              "details":{"format":"gguf","family":"llama","parameter_size":"3.2B","quantization_level":"Q4_K_M"}}]}
            """);

        var models = await _client.GetFromJsonAsync<JsonElement>("/api/v1/models");

        var m = Assert.Single(models.EnumerateArray());
        Assert.Equal("llama3.2:latest", m.GetProperty("name").GetString());
        Assert.Equal(2019393189, m.GetProperty("sizeBytes").GetInt64());
        Assert.Equal("3.2B", m.GetProperty("parameterSize").GetString());
        Assert.Equal("/api/tags", Assert.Single(_factory.Ollama.Calls).Path);
    }

    [Fact]
    public async Task Models_running_calls_ps()
    {
        _factory.Ollama.Respond = _ => Json("""{"models":[{"name":"llama3.2:latest","size":3000,"size_vram":0,"expires_at":"2026-12-19T10:25:30Z"}]}""");

        var models = await _client.GetFromJsonAsync<JsonElement>("/api/v1/models/running");

        Assert.Equal("llama3.2:latest", models[0].GetProperty("name").GetString());
        Assert.Equal("/api/ps", Assert.Single(_factory.Ollama.Calls).Path);
    }

    [Fact]
    public async Task Show_model_accepts_names_with_colon_and_slash()
    {
        _factory.Ollama.Respond = _ => Json("""{"details":{"family":"qwen2"},"capabilities":["completion"],"model_info":{"general.architecture":"qwen2"}}""");

        var details = await _client.GetFromJsonAsync<JsonElement>("/api/v1/models/hf.co/someone/model:Q4_K_M");

        Assert.Equal("hf.co/someone/model:Q4_K_M", details.GetProperty("name").GetString());
        Assert.Equal("qwen2", details.GetProperty("family").GetString());
        var sent = Assert.Single(_factory.Ollama.Calls);
        Assert.Equal("/api/show", sent.Path);
        Assert.Equal("hf.co/someone/model:Q4_K_M", sent.Json.GetProperty("model").GetString());
    }

    [Fact]
    public async Task Delete_model_returns_204()
    {
        _factory.Ollama.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK);

        var response = await _client.DeleteAsync("/api/v1/models/qwen2.5:0.5b");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var sent = Assert.Single(_factory.Ollama.Calls);
        Assert.Equal(HttpMethod.Delete, sent.Method);
        Assert.Equal("/api/delete", sent.Path);
        Assert.Equal("qwen2.5:0.5b", sent.Json.GetProperty("model").GetString());
    }

    [Fact]
    public async Task Delete_missing_model_returns_404()
    {
        _factory.Ollama.Respond = _ => Json("""{"error":"model 'gone' not found"}""", HttpStatusCode.NotFound);

        var response = await _client.DeleteAsync("/api/v1/models/gone");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Pull_waits_and_returns_status()
    {
        _factory.Ollama.Respond = _ => Json("""{"status":"success"}""");

        var response = await _client.PostAsJsonAsync("/api/v1/models/pull", new { name = "qwen2.5:0.5b" });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("success", body.GetProperty("status").GetString());
        Assert.False(Assert.Single(_factory.Ollama.Calls).Json.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task PullStream_reports_percent()
    {
        _factory.Ollama.Respond = _ => NdJson(
            """{"status":"pulling manifest"}""",
            """{"status":"pulling abc","digest":"sha256:abc","total":200,"completed":50}""",
            """{"status":"success"}""");

        var response = await _client.PostAsJsonAsync("/api/v1/models/pull/stream", new { name = "qwen2.5:0.5b" });

        var events = SseParser.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(3, events.Count);
        Assert.Equal(25, events[1].Data.GetProperty("percent").GetDouble());
        Assert.Equal("success", events[2].Data.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Health_reports_ollama_version()
    {
        _factory.Ollama.Respond = _ => Json("""{"version":"0.13.5"}""");

        var health = await _factory.CreateClient().GetFromJsonAsync<JsonElement>("/health");

        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("0.13.5", health.GetProperty("ollamaVersion").GetString());
    }

    [Fact]
    public async Task Health_returns_503_when_ollama_is_down()
    {
        _factory.Ollama.Respond = _ => throw new HttpRequestException("Connection refused");

        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ollama_unavailable", body.GetProperty("status").GetString());
    }
}
