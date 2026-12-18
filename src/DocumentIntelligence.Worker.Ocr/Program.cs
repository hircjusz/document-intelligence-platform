using DocumentIntelligence.ServiceDefaults;
using DocumentIntelligence.Worker.Ocr;
using Microsoft.AspNetCore.Builder;

// OCR worker (Stage 1 task 5): consumes ProcessDocument messages, extracts text, stores pages.
// Settings: ConnectionStrings:DocumentIntelligence (or Sql:*), Storage:Blob:*, Messaging:ServiceBus:*
// (user secrets or environment variables locally, managed identity in Azure, ADR 0012).
// It is a minimal web host only so that Container Apps can probe /health/live and /health/ready
// (task 8); it has no ingress and serves nothing else.
var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("worker-ocr");
builder.Services.AddOcrWorker(builder.Configuration);
builder.UseHealthPortWhenNoneConfigured();

var app = builder.Build();

app.MapHealthEndpoints();

app.Run();

// Kept internal (the web SDK would make it public): tests host the API's Program, not this one.
internal sealed partial class Program;
