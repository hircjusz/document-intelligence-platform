# CLAUDE.md

Guidance for Claude (and other contributors) working in this repository.

## What this is

**Document Intelligence Platform**: a standalone, cloud-native platform that ingests PDFs and images, runs OCR, recognizes structure, classifies documents, extracts structured data, indexes content and exposes the results through an API.

It is a product in its own right, not a module of another system.

- The CRM is **one client** of the platform. Others may follow (accounting: invoices; HR: contracts; legal: court filings and rulings).
- Clients know **only the public API**. They must never depend on which OCR engine (Tesseract, Azure Document Intelligence, anything else) or which AI model runs underneath.
- The repo is also a hands-on learning vehicle for the Microsoft **AI-200** exam. Infrastructure is added when a product feature needs it, never just to tick an exercise.

## Current state and focus

- The repository is at the very start: only `README.md` and this file exist.
- **Current focus: Stage 1, Document Processing MVP** (see Roadmap).
- Build, test and run commands are **TBD**. Do not invent them; add them here once the solution exists.

## Tech rules

- **C# / .NET 10 only.** ASP.NET Core for the API, .NET Worker Services for background processing, Azure Functions (.NET isolated) where serverless fits. No Python in this repo.
- PostgreSQL is the primary store (metadata, OCR text, full-text search; later pgvector).
- Infrastructure as code: Terraform. CI/CD: GitHub Actions.
- Local development runs on **Docker Compose** (PostgreSQL, Azurite for Blob, Service Bus emulator, etc.). Azure resources are created only for a concrete exercise or deployment and torn down afterwards.
- When using an Azure SDK or .NET API, check the current Microsoft Learn docs rather than relying on memory.

## Target architecture (end state, not day one)

```
Clients (CRM, ...) ──► Document Intelligence API (ASP.NET Core, .NET 10)
                         upload · metadata · processing requests
                         search · results · extracted data · AI summaries
                              │
          ┌───────────────────┼─────────────────────────┐
          ▼                   ▼                         ▼
   Azure Blob Storage   Azure Service Bus         Azure SQL / PostgreSQL
   originals,           DocumentUploaded,         metadata, OCR text, FTS
   processed files      OCRRequested,
                        AnalysisRequested
                              │
                              ▼
                 Processing workers (.NET)
                 - OCR worker: Tesseract / Azure Document Intelligence
                 - AI worker: Azure AI / LLM (classification, extraction)
                 - Indexing worker
                              │
                              ▼
                 Azure AI Search / pgvector: semantic and vector search
```

Start as a **modular monolith**: the API plus one worker. Split components into separate deployables only when there is a reason to.

## Roadmap

Every stage ends with working functionality.

1. **Document Processing MVP** (current). .NET 10 Web API, Blob Storage, PostgreSQL, Service Bus, background worker, Tesseract / Azure Document Intelligence, full-text search.
   *Done when:* you upload a PDF and can search for any phrase in its content.
2. **Event-driven architecture.** Event Grid, Azure Functions, Service Bus topics/subscriptions, dead-letter queue, retry policies, idempotency.
   *Done when:* processing survives failures and heavy load.
3. **AI and RAG.** Embeddings, PostgreSQL + pgvector, Cosmos DB for NoSQL, Change Feed Processor, Azure Managed Redis, semantic search, RAG with metadata filtering.
   *Done when:* you ask about document content and get an answer citing source pages.
4. **Containerization and scaling.** Docker, Azure Container Registry, ACR Tasks, Azure Container Apps, KEDA, revisions, AKS and Kubernetes manifests.
   *Done when:* document processing scales automatically.
5. **Security and observability.** Managed Identity, Key Vault, App Configuration, OpenTelemetry, Application Insights, Log Analytics and KQL.
   *Done when:* production-grade access control and full diagnostics.

## Planned repository layout

Create folders as they are needed; do not scaffold empty projects ahead of time.

```
src/
  DocumentIntelligence.Api/
  DocumentIntelligence.Application/
  DocumentIntelligence.Domain/
  DocumentIntelligence.Infrastructure/
  DocumentIntelligence.Worker.Ocr/
  DocumentIntelligence.Worker.Ai/
  DocumentIntelligence.Worker.Indexing/
  DocumentIntelligence.Functions/
tests/
  UnitTests/
  IntegrationTests/
  ArchitectureTests/
infrastructure/
  terraform/
  docker/
  kubernetes/
docs/
  architecture/
  decisions/      # ADRs
  ai-200/         # learning notes mapped to features
docker-compose.yml
```

Dependency direction: `Api` / workers → `Application` → `Domain`; `Infrastructure` implements `Application` abstractions. `Domain` references nothing else. Engine-specific code (Tesseract, Azure Document Intelligence, LLM providers) lives in `Infrastructure` behind interfaces.

## API contract (sketch)

```
POST /api/documents                 -> 202 { "documentId": "<uuid>", "status": "Queued" }
GET  /api/documents/{id}/status
GET  /api/documents/{id}/text
GET  /api/documents/{id}/search
GET  /api/documents/{id}/analysis
```

Processing is asynchronous. A webhook to notify clients when processing completes is planned. Responses must not leak engine-specific details. Treat the API as a public contract: version breaking changes.

## Cost rules

Do not provision Azure services before their stage needs them.

| Service | When |
|---|---|
| Blob Storage, PostgreSQL | From the start |
| Application Insights | Already in the MVP |
| Azure Document Intelligence | As needed |
| Service Bus | Stage 2 in Azure (emulator locally for the MVP) |
| Cosmos DB, Azure Managed Redis | Stage 3 |
| Container Apps | Stage 4 |
| AKS | Lab exercises only |
| Key Vault | Stage 5 |

## Two backlogs

- **Product backlog**: platform features.
- **AI-200 learning backlog**: exam skills practised while building those features (ACR, Container Apps, KEDA, AKS, Cosmos DB + Change Feed, pgvector, Redis, Service Bus, Event Grid, Functions, Key Vault, App Configuration, OpenTelemetry, KQL). Notes go in `docs/ai-200/`.

AI-200 also expects basic Python; that is learned separately and stays out of this repo.

## Conventions

- Never push to `main`. Work on a branch and open a pull request.
- Record significant architecture decisions as ADRs in `docs/decisions/`.
- Add tests with behavior changes: unit tests for domain/application logic, integration tests against Docker Compose services, architecture tests to enforce layer boundaries.
- Message handlers must be idempotent; assume at-least-once delivery.
- No secrets in the repo. Use user secrets / environment variables locally, Key Vault and Managed Identity in Azure.
- Repo files are written in English.
