using System.Text.Json.Serialization;
using DocumentIntelligence.Api;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Api.Endpoints;
using DocumentIntelligence.Api.Mcp;
using DocumentIntelligence.Api.Security;
using DocumentIntelligence.Application;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Infrastructure;
using DocumentIntelligence.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

// Telemetry (Application Insights when APPLICATIONINSIGHTS_CONNECTION_STRING is set) and health checks.
builder.AddServiceDefaults("api");

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// Numbers are JSON numbers only (the web default also reads them from strings), so the OpenAPI
// document types them as integers and the panel's generated client gets plain numbers.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddOpenApi();

// Entra ID bearer tokens (or the Development scheme locally), workspace allowlist and CORS for the panel.
builder.AddApiSecurity();

builder.Services.AddQuestionRateLimit();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddOutboxDispatcher(builder.Configuration);
builder.Services.AddMcpServer().WithHttpTransport().WithTools<DocumentTools>();

builder.Services.AddSingleton(builder.Configuration.GetSection("Uploads").Get<UploadPolicy>() ?? new UploadPolicy());
builder.Services.AddScoped<UploadDocumentHandler>();

var app = builder.Build();

// Unhandled errors become RFC 9457 problem details without stack traces or internals (NFR-SEC-5).
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseApiSecurity();
app.UseRateLimiter();

app.MapHealthEndpoints();
var openApi = app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    // The panel generates its typed client from this document during development.
    openApi.AllowAnonymous();
}

app.MapUploadEndpoints();
app.MapDocumentEndpoints();
app.MapSearchEndpoints();
app.MapQuestionEndpoints();
app.MapChatEndpoints();
app.MapCategoryEndpoints();
app.MapFeatureEndpoints();
if (app.Environment.IsDevelopment())
{
    // Local only until /mcp has its own Entra ID token and read-only scope.
    app.MapMcp("/mcp");
}

app.Run();
