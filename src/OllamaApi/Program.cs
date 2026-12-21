using System.Reflection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using OllamaApi.Middleware;
using OllamaApi.Options;
using OllamaApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Options
builder.Services.AddOptions<OllamaOptions>()
    .Bind(builder.Configuration.GetSection(OllamaOptions.Section))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.Section));

// Ollama client
builder.Services.AddHttpClient<IOllamaClient, OllamaClient>((sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
    http.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromMinutes(o.RequestTimeoutMinutes);
});

// MVC, errors, Swagger
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Ollama REST API",
        Version = "v1",
        Description = "Run local AI models through Ollama. Every /api route needs the X-Api-Key header.",
    });
    c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = ApiKeyMiddleware.HeaderName,
        Description = "Your API key (Auth:ApiKeys in appsettings.Development.json, see README).",
    });
    c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("ApiKey", doc)] = [],
    });

    var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

var auth = app.Services.GetRequiredService<IOptions<AuthOptions>>().Value;
if (!auth.ApiKeys.Any(k => !string.IsNullOrWhiteSpace(k)))
{
    app.Logger.LogWarning(
        "No API key is configured, so every /api request will get 401. Add one under " +
        "Auth:ApiKeys in appsettings.Development.json, or set the Auth__ApiKeys__0 environment variable.");
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Ollama REST API v1"));
}

app.UseMiddleware<ApiKeyMiddleware>();
app.MapControllers();

app.Run();

public partial class Program;
