---
name: verify
description: Build, launch and drive the Ollama REST API (ASP.NET Core) to verify a change at runtime.
---

# Verify the Ollama REST API

## Build and launch (isolated)
Visual Studio often has `src/OllamaApi/bin` locked by a running instance, so build to a separate folder
and use a port other than 5080 (VS's `http` profile):

```powershell
$out = "<scratch dir>\oa-verify"
dotnet build src/OllamaApi -o $out -v q -nologo
$env:ASPNETCORE_ENVIRONMENT = "Development"   # Swagger + appsettings.Development.json (holds the API key)
$env:ASPNETCORE_URLS = "http://localhost:5092"
$p = Start-Process dotnet -ArgumentList "`"$out\OllamaApi.dll`"" -WorkingDirectory $out -RedirectStandardOutput "$out\run.log" -PassThru -WindowStyle Hidden
# ... drive ...
Stop-Process -Id $p.Id
```

Startup log should NOT contain "No API key is configured".

## Drive
- Swagger UI: http://localhost:5092/swagger → Authorize (X-Api-Key) → Try it out → Execute.
  Swagger's response table can show the previous response; confirm with network requests.
- curl: `curl.exe -H "X-Api-Key: <key>" http://localhost:5092/api/v1/models`
- Read the key from `$out\appsettings.Development.json` (`Auth.ApiKeys[0]`) instead of retyping it.
- Open without a key: `/health`, `/swagger/*`. Everything under `/api` needs the key.
- First chat call loads llama3.2 (~20 s on this CPU-only machine); later calls take a few seconds.

## Gotchas
- Ollama must be running (tray app, `localhost:11434`); `/health` reports it.
- `dotnet user-secrets` run from the Claude desktop app writes to the app's private AppData copy,
  which Visual Studio can't see. The key lives in appsettings.Development.json instead.
- Smart App Control blocks the unsigned DLL if it's turned back on (0x800711C7).
