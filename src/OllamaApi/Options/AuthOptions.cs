namespace OllamaApi.Options;

/// <summary>
/// API keys accepted in the X-Api-Key header (section "Auth").
/// For local development, keys go in appsettings.Development.json; elsewhere, use environment
/// variables (Auth__ApiKeys__0). Don't commit a real key.
/// </summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    public string[] ApiKeys { get; set; } = [];
}
