namespace OllamaApi.Options;

/// <summary>
/// API keys accepted in the X-Api-Key header (section "Auth").
/// Keep keys in user-secrets or environment variables (Auth__ApiKeys__0), never in appsettings.json.
/// </summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    public string[] ApiKeys { get; set; } = [];
}
