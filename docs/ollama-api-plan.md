# Plan: Ollama REST API (ASP.NET Core, .NET 10)

## Context
You want your own REST API in front of locally running AI models, served by Ollama. Your apps then call one stable, documented, key-protected API, not Ollama's raw endpoints. The API has:
- chat and text generation, each in two forms: a **non-streaming** endpoint that returns the whole answer as JSON, and a **streaming** endpoint that sends tokens as Server-Sent Events (SSE)
- model management (list, show, list running, pull, delete)
- embeddings
- API key authentication

What the machine has: the .NET 10 SDK (10.0.401). Node and Python are not installed. Ollama is not installed and not running on `localhost:11434`. The code follows the layout of the sibling `sql-query-builder/backend/SqlQueryBuilder` project (Controllers / Services / DTOs, Swagger, `Program.cs` style), but targets `net10.0`.

## Step 0: save the plan (CLAUDE.md rule)
Create `D:\Practice Projects\Claude Code\docs\` and copy this plan to `docs\ollama-api-plan.md`.

## Step 1: install the required software (you asked for this; approving the plan approves these installs)
What the machine has: winget 1.30, .NET 10 SDK, 32 GB RAM, Intel UHD 620 with no discrete GPU, 81 GB free on C:. Models will run on the CPU. A 3B model gives a usable few tokens per second; bigger models would be slow.

1. **Install Ollama** with `winget install --id Ollama.Ollama -e --accept-source-agreements --accept-package-agreements`.
   - Source: the official Ollama installer from the winget community repository. It is a per-user install to `%LOCALAPPDATA%\Programs\Ollama`, so no admin rights are needed.
   - The two `--accept` flags accept the winget source terms and Ollama's license for you.
   - The installer adds `ollama` to your user PATH. Ollama then runs in the background (tray icon) on `http://localhost:11434` and starts with Windows.
2. Make sure the server is up: `GET http://localhost:11434/api/version`. If it isn't running, start it with `ollama serve` in the background. Until the shell's PATH refreshes, call `ollama.exe` by its full path.
3. **Pull models.** They are stored in `C:\Users\<you>\.ollama\models`, about 2.7 GB in total:
   - `llama3.2` (3B, ~2.0 GB): the default model for chat and generate
   - `nomic-embed-text` (~274 MB): the default model for embeddings
   - `qwen2.5:0.5b` (~400 MB): used to test pull and delete through the API, then deleted
4. Quick check with Ollama alone: `ollama run llama3.2 "Say hi"` should return text.

Nothing else needs installing. The .NET 10 SDK is already present, and NuGet packages restore during build. No Node, Python or GPU drivers are needed.

## Layout
```
ollama-api/
  OllamaApi.slnx
  README.md                      # setup, Ollama install, curl examples
  src/OllamaApi/
    OllamaApi.csproj             # net10.0, Swashbuckle.AspNetCore
    Program.cs
    appsettings.json             # Ollama:BaseUrl, DefaultModel, timeouts; Auth:ApiKeys = []
    appsettings.Development.json
    Properties/launchSettings.json   # http://localhost:5080
    OllamaApi.http               # ready-made requests for VS / VS Code
    Options/OllamaOptions.cs, AuthOptions.cs
    Services/IOllamaClient.cs, OllamaClient.cs      # typed HttpClient wrapper
    Services/OllamaException.cs                     # carries upstream status code
    Controllers/ChatController.cs
    Controllers/GenerateController.cs
    Controllers/EmbeddingsController.cs
    Controllers/ModelsController.cs
    Controllers/HealthController.cs
    DTOs/ChatDtos.cs, GenerateDtos.cs, EmbeddingDtos.cs, ModelDtos.cs, CommonDtos.cs (ModelOptions, UsageStats)
    Ollama/OllamaWireModels.cs   # snake_case shapes Ollama sends and receives (kept apart from public DTOs)
    Middleware/ApiKeyMiddleware.cs
    Middleware/ExceptionHandler.cs                  # IExceptionHandler -> ProblemDetails
  tests/OllamaApi.Tests/
    OllamaApi.Tests.csproj       # xUnit + Microsoft.AspNetCore.Mvc.Testing
    FakeOllamaHandler.cs         # stub HttpMessageHandler: canned JSON / NDJSON
    ChatEndpointTests.cs, ModelsEndpointTests.cs, AuthTests.cs
```

## Endpoints (all under `/api/v1`, all need `X-Api-Key` except `/health`)

| Method | Route | Ollama call | Notes |
|---|---|---|---|
| POST | `/chat` | `POST /api/chat` stream=false | Returns `{ model, message{role,content}, doneReason, usage }` |
| POST | `/chat/stream` | `POST /api/chat` stream=true | SSE, one event per chunk `{ content, done }`; the last event carries `usage` |
| POST | `/generate` | `POST /api/generate` stream=false | Body: `prompt`, optional `system` |
| POST | `/generate/stream` | `POST /api/generate` stream=true | SSE, same shape as chat stream |
| POST | `/embeddings` | `POST /api/embed` | Body: `input: string[]`; returns `embeddings: float[][]` |
| GET | `/models` | `GET /api/tags` | Installed models (name, size, family, parameter size, quantization, modified) |
| GET | `/models/running` | `GET /api/ps` | Models loaded in memory |
| GET | `/models/{**name}` | `POST /api/show` | Catch-all route, because names can contain `:` and `/` (`llama3.2:latest`, `hf.co/...`) |
| POST | `/models/pull` | `POST /api/pull` stream=false | Waits until the download finishes |
| POST | `/models/pull/stream` | `POST /api/pull` stream=true | SSE download progress `{ status, completed, total, percent }` |
| DELETE | `/models/{**name}` | `DELETE /api/delete` | 204 on success, 404 if the model is missing |
| GET | `/health` | `GET /api/version` | Anonymous; returns `{ status, ollamaVersion }`, or 503 if Ollama is down |

**Request bodies**: `model` is optional and falls back to `Ollama:DefaultModel` (default `llama3.2`). Chat takes `messages: [{role, content}]`, where role is system/user/assistant. Optional `options` covers temperature, topP, topK, numCtx, numPredict, seed and stop. Also optional: `format` ("json" for JSON mode) and `keepAlive`. Validation uses DataAnnotations, so bad input gets an automatic 400 ProblemDetails.

**Usage stats** (from Ollama's final chunk): `promptTokens`, `completionTokens`, `totalDurationMs`, `tokensPerSecond`.

## Key implementation details
- **OllamaClient** (typed `HttpClient`, registered with `AddHttpClient<IOllamaClient, OllamaClient>`): base URL from config, with a long timeout (default 10 min) because local inference can be slow. It uses `System.Text.Json` with snake_case naming for the wire models.
  - Non-streaming methods send `stream:false` and return a deserialized response.
  - Streaming methods return `IAsyncEnumerable<T>`. They send the request with `HttpCompletionOption.ResponseHeadersRead`, read the NDJSON body line by line with a `StreamReader`, deserialize each line and `yield` it. They take a `CancellationToken`, so a client disconnect (`HttpContext.RequestAborted`) stops generation upstream.
  - A failed upstream call (an Ollama error code, or `HttpRequestException` when Ollama is down) becomes an `OllamaException(statusCode, message)`.
- **SSE**: the streaming actions return `TypedResults.ServerSentEvents(asyncEnumerable)`, which is built into .NET 10 (`System.Net.ServerSentEvents`). Controllers can return `IResult`. A mid-stream failure sends a final `event: error` with the message, because the 200 status has already been sent.
- **Errors**: `IExceptionHandler` turns errors into ProblemDetails. An `OllamaException` maps to its status (404 means the model was not found, with a hint to pull it). Connection refused maps to 503 "Ollama is not running at {BaseUrl}". Anything else is a 500 that hides internal details.
- **API key auth**: `ApiKeyMiddleware` reads the `X-Api-Key` header and compares it against `Auth:ApiKeys` using `CryptographicOperations.FixedTimeEquals`. It returns 401 ProblemDetails if the header is missing or wrong. `/health` and `/swagger` skip the check.
  - **Fail closed**: if no key is configured, protected endpoints return 401 and a warning is logged at startup.
  - Keys come from `dotnet user-secrets` or the environment variable `Auth__ApiKeys__0`, never from `appsettings.json`, so no secret gets committed.
- **Swagger** (Development only): Swashbuckle UI at `/swagger`, with an `ApiKey` security scheme so you can try requests from the UI.
- **Program.cs**: options binding with `ValidateOnStart`, controllers, Swagger, `AddProblemDetails`, the exception handler, then the API key middleware, then `MapControllers`.
- **No CORS by default**: there is no frontend. It can be added later through config, the way the sibling project does it.

## Verification
1. `dotnet build` and `dotnet test` in `ollama-api/`. The tests use `WebApplicationFactory` with `FakeOllamaHandler` replacing the real Ollama, so they run without Ollama installed. They cover:
   - non-streaming chat mapping and usage stats
   - SSE stream parsing: several chunks plus a final usage event
   - default model fallback
   - 401 for a missing or wrong key, and `/health` reachable without a key
   - upstream 404 becomes a 404 ProblemDetails; connection refused becomes 503
   - model names containing `:` and `/` in the catch-all route
2. End-to-end with the real Ollama and models from Step 1 (I run all of this):
   - Generate a random API key and store it with `dotnet user-secrets set "Auth:ApiKeys:0" ...` in `src/OllamaApi`. I'll tell you where it's stored, without printing the key in chat.
   - Start the API in the background with `dotnet run` in `src/OllamaApi`.
   - Then I check:
     - `GET /health` reports the Ollama version
     - `POST /api/v1/chat` returns a full answer
     - `curl -N` on `/api/v1/chat/stream` shows tokens arriving one at a time
     - `/embeddings` returns vectors
     - `/models` lists the pulled models
     - pull and delete work on a small model such as `qwen2.5:0.5b`
     - the same requests without a key get 401
   - All of these requests are also in `OllamaApi.http` and the README.
