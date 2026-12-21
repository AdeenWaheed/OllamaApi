using System.Net;
using System.Text;
using System.Text.Json;

namespace OllamaApi.Tests;

/// <summary>Stands in for the Ollama server: records each request and answers with canned responses.</summary>
public sealed class FakeOllamaHandler : HttpMessageHandler
{
    public sealed record Call(HttpMethod Method, string Path, string? Body)
    {
        public JsonElement Json => JsonDocument.Parse(Body ?? "{}").RootElement;
    }

    public List<Call> Calls { get; } = [];

    /// <summary>Set by each test. Throw HttpRequestException to simulate Ollama being down.</summary>
    public Func<Call, HttpResponseMessage> Respond { get; set; } =
        _ => Json("""{"error":"no responder set"}""", HttpStatusCode.InternalServerError);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        var call = new Call(request.Method, request.RequestUri!.AbsolutePath, body);
        lock (Calls) Calls.Add(call);
        return Respond(call);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage NdJson(params string[] lines) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Join("\n", lines) + "\n", Encoding.UTF8, "application/x-ndjson"),
        };
}
