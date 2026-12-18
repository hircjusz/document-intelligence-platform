using DocumentIntelligence.Api;
using DocumentIntelligence.Api.Documents;
using DocumentIntelligence.Api.Endpoints;
using DocumentIntelligence.Application;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddOutboxDispatcher(builder.Configuration);

builder.Services.AddSingleton(builder.Configuration.GetSection("Uploads").Get<UploadPolicy>() ?? new UploadPolicy());
builder.Services.AddScoped<UploadDocumentHandler>();

var app = builder.Build();

// Unhandled errors become RFC 9457 problem details without stack traces or internals (NFR-SEC-5).
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.MapUploadEndpoints();
app.MapDocumentEndpoints();
app.MapSearchEndpoints();
app.MapCategoryEndpoints();

app.Run();
