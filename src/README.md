# src

Production code. One folder per .NET project, named `DocumentIntelligence.<Part>`.

| Project | Purpose | Stage |
|---|---|---|
| `DocumentIntelligence.Api` | ASP.NET Core public API: upload, status, text, search, analysis | 1 |
| `DocumentIntelligence.Web` | React + TypeScript + Tailwind admin panel: sign-in (Entra ID / MSAL), upload, status, search. Hosted on Azure Static Web Apps | 1 |
| `DocumentIntelligence.Application` | Use cases, commands/queries, ports (interfaces) | 1 |
| `DocumentIntelligence.Domain` | Entities, value objects, domain events. No dependencies | 1 |
| `DocumentIntelligence.Infrastructure` | Adapters: Azure SQL, Blob Storage, Service Bus, OCR engines, LLM providers | 1 |
| `DocumentIntelligence.ServiceDefaults` | Host defaults shared by the API and workers: telemetry (Microsoft OpenTelemetry Distro), health endpoints (ADR 0014) | 1 |
| `DocumentIntelligence.Worker.Ocr` | Background worker: OCR and text extraction | 1 |
| `DocumentIntelligence.Worker.Ai` | Classification, extraction, embeddings, summaries | 3 |
| `DocumentIntelligence.Worker.Indexing` | Full-text and vector indexing | 3 |
| `DocumentIntelligence.Functions` | Azure Functions (.NET isolated): Event Grid / Blob triggers | 2 |

Projects are created when their stage starts, not ahead of time. The Stage 1 backend projects (`Domain`, `Application`, `Infrastructure`, `Api`, `Worker.Ocr`) exist as empty layers; `Web` (task 10) is the React panel, see its README.
