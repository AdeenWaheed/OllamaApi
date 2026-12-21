using System.Text.Json;

namespace OllamaApi.Tests;

/// <summary>Minimal Server-Sent Events parser for test assertions.</summary>
public static class SseParser
{
    public sealed record SseEvent(string Event, JsonElement Data);

    public static List<SseEvent> Parse(string text)
    {
        var events = new List<SseEvent>();
        foreach (var block in text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            string name = "message";
            var data = new List<string>();
            foreach (var line in block.Split('\n'))
            {
                if (line.StartsWith("event:")) name = line[6..].Trim();
                else if (line.StartsWith("data:")) data.Add(line[5..].TrimStart());
            }
            if (data.Count > 0)
                events.Add(new SseEvent(name, JsonDocument.Parse(string.Join("\n", data)).RootElement));
        }
        return events;
    }
}
