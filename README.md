# Ollama REST API

An ASP.NET Core (.NET 10) REST API for running AI models locally through [Ollama](https://ollama.com).
Your apps call this API, with an API key; it talks to Ollama on `http://localhost:11434`.

- **Chat** and **generate**, each with a non-streaming endpoint (the whole answer as JSON) and a streaming one (Server-Sent Events, token by token)
- **Embeddings** for search, similarity and RAG
- **Model management**: list, see what's running, show details, pull (with live progress) and delete
- **API key auth** via the `X-Api-Key` header, errors as standard ProblemDetails JSON, and Swagger UI

## Requirements

| Software | How to get it |
|---|---|
| .NET SDK 10 or later (builds `net10.0`) | https://dotnet.microsoft.com/download |
| Ollama | `winget install --id Ollama.Ollama -e` |
| A chat model | `ollama pull llama3.2` (~2 GB) |
| An embedding model | `ollama pull nomic-embed-text` (~274 MB) |

After installing, Ollama runs in the background (tray icon) and starts with Windows.
The first start can take a minute or two while it detects GPUs.
Without a supported GPU, models run on the CPU. Small models (1–3B parameters) are the practical choice there.

> **Windows Smart App Control.** If Smart App Control is on, Windows blocks the unsigned `OllamaApi.dll` you build:
> *"An Application Control policy has blocked this file"*. The build succeeds, but neither `dotnet run` nor `dotnet test` can load it.
> Smart App Control is under Windows Security → App & browser control. Read Windows' warning before you change it.
> Ollama itself is signed and is not affected.

## Run it

Put your API key in `src/OllamaApi/appsettings.Development.json`. It's read only in Development, which is what Visual Studio and `dotnet run` use:

```json
"Auth": {
  "ApiKeys": [ "<a-long-random-key>" ]
}
```

Then run it from Visual Studio (F5, opens Swagger) or:

```powershell
cd src/OllamaApi
dotnet run
```

The API listens on **http://localhost:5080**. Swagger UI is at http://localhost:5080/swagger, in Development only.
To try the protected endpoints there, click **Authorize** and paste your key.

- If you set no key, every `/api` request gets **401**. The API fails closed on purpose, and a warning is logged at startup.
- To make a random key: `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))`
- The key is stored as plain text in the project. Don't commit a real key: remove it first or add the file to `.gitignore`.
- Outside Development, set the environment variable `Auth__ApiKeys__0` instead.
- To accept several keys, add more entries to the `ApiKeys` array (or `Auth__ApiKeys__1`, and so on).

## Endpoints

All `/api/v1/*` routes need `X-Api-Key`. `/health` does not.

| Method | Route | What it does |
|---|---|---|
| GET | `/health` | Is this API up, and can it reach Ollama? (`503` if not) |
| POST | `/api/v1/chat` | Chat, whole answer at once |
| POST | `/api/v1/chat/stream` | Chat, streamed as SSE |
| POST | `/api/v1/generate` | Single prompt, whole answer at once |
| POST | `/api/v1/generate/stream` | Single prompt, streamed as SSE |
| POST | `/api/v1/embeddings` | Vector embeddings for one or more texts |
| GET | `/api/v1/models` | Installed models |
| GET | `/api/v1/models/running` | Models loaded in memory |
| GET | `/api/v1/models/{name}` | Model details. Names may contain `:` and `/` |
| POST | `/api/v1/models/pull` | Download a model and wait until it finishes |
| POST | `/api/v1/models/pull/stream` | Download a model with SSE progress |
| DELETE | `/api/v1/models/{name}` | Delete a model (`204`) |

### Request bodies

```jsonc
// POST /api/v1/chat and /chat/stream
{
  "model": "llama3.2",                 // optional, default from Ollama:DefaultModel
  "messages": [                        // required; role = system | user | assistant | tool
    { "role": "system", "content": "You are concise." },
    { "role": "user", "content": "Hi!" }
  ],
  "options": {                         // all optional
    "temperature": 0.7, "topP": 0.9, "topK": 40,
    "numCtx": 4096, "numPredict": 256, "seed": 42, "stop": ["\n\n"]
  },
  "format": "json",                    // optional: "json", or a JSON schema object
  "keepAlive": "5m"                    // optional: how long Ollama keeps the model loaded
}

// POST /api/v1/generate and /generate/stream
{ "prompt": "Capital of France?", "system": "One word.", "model": "llama3.2", "options": { } }

// POST /api/v1/embeddings
{ "input": ["first text", "second text"], "model": "nomic-embed-text" }

// POST /api/v1/models/pull and /pull/stream
{ "name": "qwen2.5:0.5b" }
```

### Responses

Non-streaming chat:

```json
{
  "model": "llama3.2",
  "message": { "role": "assistant", "content": "Hello! How can I help?" },
  "doneReason": "stop",
  "usage": { "promptTokens": 26, "completionTokens": 9, "totalDurationMs": 1840.2, "tokensPerSecond": 11.3 }
}
```

Streaming endpoints send `Content-Type: text/event-stream`, with one event per chunk:

```
data: {"content":"Hel","done":false,"doneReason":null,"usage":null}

data: {"content":"lo!","done":false,"doneReason":null,"usage":null}

data: {"content":"","done":true,"doneReason":"stop","usage":{"promptTokens":26,"completionTokens":3,...}}
```

Failures before streaming starts (unknown model, Ollama down) return a normal error status with ProblemDetails.
If a stream fails midway, it ends with `event: error` / `data: {"error":"..."}`.
Closing the connection stops generation.

### Errors

Errors come back as `application/problem+json`:

| Status | Meaning |
|---|---|
| 400 | Invalid request body (validation details included) |
| 401 | Missing or wrong `X-Api-Key` |
| 404 | Model not installed. Pull it first |
| 502 | Ollama reported an error (e.g. out of memory) |
| 503 | Ollama isn't running or reachable |
| 504 | Ollama took longer than `Ollama:RequestTimeoutMinutes` |

## Examples (PowerShell)

Use `curl.exe`, not the PowerShell alias `curl`.

```powershell
$key = "<your-key>"
curl.exe -s http://localhost:5080/health
```
```powershell
curl.exe -s http://localhost:5080/api/v1/chat -H "X-Api-Key: $key" -H "Content-Type: application/json" -d '{\"messages\":[{\"role\":\"user\",\"content\":\"Say hi\"}]}'
```
```powershell
curl.exe -N http://localhost:5080/api/v1/chat/stream -H "X-Api-Key: $key" -H "Content-Type: application/json" -d '{\"messages\":[{\"role\":\"user\",\"content\":\"Write a haiku\"}]}'
```

`src/OllamaApi/OllamaApi.http` has ready-made requests for every endpoint.

## Configuration (`src/OllamaApi/appsettings.json`)

| Key | Default | Meaning |
|---|---|---|
| `Ollama:BaseUrl` | `http://localhost:11434` | Where Ollama listens |
| `Ollama:DefaultModel` | `llama3.2` | Chat and generate model when a request names none |
| `Ollama:DefaultEmbeddingModel` | `nomic-embed-text` | Embedding model when a request names none |
| `Ollama:RequestTimeoutMinutes` | `10` | Time limit for non-streaming calls |
| `Auth:ApiKeys` | `[]` | Accepted keys. Leave empty here; set them in `appsettings.Development.json` or env vars |

## Project layout

```
src/OllamaApi/
  Controllers/   Chat, Generate, Embeddings, Models, Health
  DTOs/          Public request and response shapes (camelCase JSON)
  Ollama/        Ollama's own wire format (snake_case), kept separate
  Services/      OllamaClient (typed HttpClient, NDJSON streaming), mappers, SSE helper
  Middleware/    API key check, exception → ProblemDetails
tests/OllamaApi.Tests/   In-memory API tests against a fake Ollama (no Ollama needed)
```

## Tests

```powershell
dotnet test
```

The tests host the API in memory and replace Ollama with a fake HTTP handler, so they don't need Ollama or any models.
