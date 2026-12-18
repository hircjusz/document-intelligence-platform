using DocumentIntelligence.Worker.Ocr;

// OCR worker (Stage 1 task 5): consumes ProcessDocument messages, extracts text, stores pages.
// Settings: ConnectionStrings:DocumentIntelligence (or Sql:*), Storage:Blob:*, Messaging:ServiceBus:*
// (user secrets or environment variables locally, managed identity in Azure, ADR 0012).
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOcrWorker(builder.Configuration);

var host = builder.Build();

host.Run();
