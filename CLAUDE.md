# CLAUDE.md

Guidance for Claude (and other contributors) working in this repository.

## What this is

**Document Intelligence Platform**: a standalone, cloud-native platform that ingests PDFs and images, runs OCR, recognizes structure, classifies documents, extracts structured data, indexes content and exposes the results through an API.

It is a product in its own right, not a module of another system.

- The CRM is a **future client** of the platform: its integration comes later and is not part of Stage 1, where the only client is the platform's own web panel. Others may follow (accounting: invoices; HR: contracts; legal: court filings and rulings).
- Clients know **only the public API**. They must never depend on which OCR engine (Tesseract, Azure Document Intelligence, anything else) or which AI model runs underneath.
- The repo is also a hands-on learning vehicle for the Microsoft **AI-200** exam. Infrastructure is added when a product feature needs it, never just to tick an exercise.

## Current state and focus

- The .NET 10 solution skeleton exists (`DocumentIntelligence.slnx`): layered projects, architecture tests and CI (Stage 1 task 1). The local Docker Compose stack runs (task 2). Domain model (`Document`, `DocumentPage`, `Category`), EF Core migrations and the full-text index exist (task 3). Read, manage and search endpoints and category CRUD exist (task 7). `POST /api/documents` uploads a file to Blob and queues it through a transactional outbox (task 4). The OCR worker consumes the queue, extracts text page by page (text layer or Tesseract OCR) and stores it, so uploaded documents become searchable (task 5). Container images for the API, the OCR worker and the EF Core migrations bundle run in the Compose profile `app` (task 11). After extraction the worker assigns a category by keyword scoring unless a user chose one (task 6). Both hosts export telemetry through the Microsoft OpenTelemetry Distro when configured and serve health probes (task 8). The API requires Entra ID bearer tokens with the `Documents.ReadWrite` scope from allowlisted users, with a Development scheme for local work (task 9). GitHub Actions pushes the three images to GHCR on merges to `main` (task 12). The React panel (`src/DocumentIntelligence.Web`) signs in with MSAL or a development mode, lists, uploads, shows and searches documents and manages categories, with a Playwright test against the Compose `app` profile (task 10). The Azure dev environment is defined in Terraform (`infrastructure/terraform/{entra-id,bootstrap,dev}`) with an OIDC deployment identity and the `Infrastructure` workflow (task 13); the `Deploy` workflow runs migrations, creates the app identities' database users and rolls out images and the panel (task 14).
- **Current focus: Stage 1, Document Processing MVP** (see Roadmap).
- Stage 1 plan: `docs/plans/stage-1-mvp.md`; requirements: `docs/requirements/`; decisions: `docs/adr/`; AI-200 backlog: `docs/ai-200/learning-backlog.md`.
- Commands are listed under Build and test below. Add new ones there when the task that creates them is merged; do not invent them.

## Build and test

Requires the .NET 10 SDK (pinned in `global.json`, roll-forward to the latest feature band). Run from the repository root.

```bash
dotnet restore DocumentIntelligence.slnx
dotnet build DocumentIntelligence.slnx -c Release           # warnings are errors
dotnet test --solution DocumentIntelligence.slnx -c Release # Microsoft.Testing.Platform runner (global.json)
dotnet test --project tests/ArchitectureTests               # one test project
dotnet format DocumentIntelligence.slnx --verify-no-changes # formatting check, as in CI
dotnet run --project src/DocumentIntelligence.Api           # API host (settings in user secrets, below); OpenAPI at /openapi/v1.json
dotnet run --project src/DocumentIntelligence.Worker.Ocr    # OCR worker host (settings and tools below)
dotnet tool restore                                         # local tools (dotnet-ef), from dotnet-tools.json
```

Database (EF Core, migrations in `src/DocumentIntelligence.Infrastructure/Persistence/Migrations`):

```bash
# apply migrations to the local container (password from .env)
dotnet ef database update --project src/DocumentIntelligence.Infrastructure \
  --connection "Server=localhost,1433;Database=DocumentIntelligence;User ID=sa;Password=<MSSQL_SA_PASSWORD>;Encrypt=True;TrustServerCertificate=True"
# add a migration after changing the model
dotnet ef migrations add <Name> --project src/DocumentIntelligence.Infrastructure --output-dir Persistence/Migrations
# integration tests against SQL Server (skipped when DOCINTEL_TEST_SQL is unset; each run uses a throw-away database)
DOCINTEL_TEST_SQL="Server=localhost,1433;User ID=sa;Password=<MSSQL_SA_PASSWORD>;Encrypt=True;TrustServerCertificate=True" \
  dotnet test --project tests/IntegrationTests
```

Running the API against the local stack (settings in user secrets, never in `appsettings.json`):

```bash
dotnet user-secrets set "ConnectionStrings:DocumentIntelligence" "Server=localhost,1433;Database=DocumentIntelligence;User ID=sa;Password=<MSSQL_SA_PASSWORD>;Encrypt=True;TrustServerCertificate=True" --project src/DocumentIntelligence.Api
dotnet user-secrets set "Storage:Blob:ConnectionString" "UseDevelopmentStorage=true" --project src/DocumentIntelligence.Api
dotnet user-secrets set "Messaging:ServiceBus:ConnectionString" "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;" --project src/DocumentIntelligence.Api
dotnet run --project src/DocumentIntelligence.Api
curl -i -F title="Test invoice" -F language=pl -F file=@invoice.pdf http://localhost:5000/api/documents   # 202 {documentId, status: Queued}
# integration tests for the upload against the stack also need (besides DOCINTEL_TEST_SQL):
DOCINTEL_TEST_BLOB="UseDevelopmentStorage=true" \
DOCINTEL_TEST_SERVICEBUS="Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;" \
  dotnet test --project tests/IntegrationTests
```

Running the OCR worker against the local stack (the same three settings as the API, in the worker's user secrets or environment variables; with `DOTNET_ENVIRONMENT=Development` for user secrets). It calls `tesseract` (with `pol` and `eng` data), `pdfinfo`, `pdftotext` and `pdftoppm` from the PATH (Ubuntu: `apt-get install tesseract-ocr tesseract-ocr-pol tesseract-ocr-eng poppler-utils`; paths configurable under `TextExtraction:*`):

```bash
dotnet user-secrets set "ConnectionStrings:DocumentIntelligence" "<as for the API>" --project src/DocumentIntelligence.Worker.Ocr
dotnet user-secrets set "Storage:Blob:ConnectionString" "UseDevelopmentStorage=true" --project src/DocumentIntelligence.Worker.Ocr
dotnet user-secrets set "Messaging:ServiceBus:ConnectionString" "<as for the API>" --project src/DocumentIntelligence.Worker.Ocr
DOTNET_ENVIRONMENT=Development dotnet run --project src/DocumentIntelligence.Worker.Ocr
# or the container image, with the tools inside (from the repository root)
docker build -f infrastructure/docker/worker-ocr/Dockerfile -t docintel-worker-ocr:local .
docker run --rm --network host -e ConnectionStrings__DocumentIntelligence="<...>" -e Storage__Blob__ConnectionString="UseDevelopmentStorage=true" -e Messaging__ServiceBus__ConnectionString="<...>" docintel-worker-ocr:local
# OCR integration tests run when the tools and a TrueType font with Polish letters (fonts-dejavu-core) are installed;
# DOCINTEL_REQUIRE_OCR=true turns a missing tool into a failure (CI)
dotnet test --project tests/IntegrationTests
```

Authentication (ADR 0006, ADR 0015; app registrations and settings in `docs/deploy/entra-id.md`):

```bash
# locally (Development environment, no AzureAd:ClientId): every request is signed in as "local-developer"
dotnet run --project src/DocumentIntelligence.Api
# real Entra ID tokens locally (values from `terraform output` in infrastructure/terraform/entra-id)
dotnet user-secrets set "AzureAd:ClientId" "<api_client_id>" --project src/DocumentIntelligence.Api
dotnet user-secrets set "Access:AllowedUsers:0" "<your userId from the 403 problem>" --project src/DocumentIntelligence.Api
curl -i -H "Authorization: Bearer <access token for api://<api_client_id>/Documents.ReadWrite>" http://localhost:5000/api/categories
```

Web panel (`src/DocumentIntelligence.Web`, Node.js 22, ADR 0016; details in its README):

```bash
cd src/DocumentIntelligence.Web
npm ci
VITE_API_BASE_URL=http://localhost:5000 npm run dev    # http://localhost:5173; development sign-in against the API's Development scheme
npm run format:check && npm run lint && npm run typecheck && npm test && npm run build   # as in CI
npm run api:fetch && npm run api:generate               # after an API contract change, with the API running in Development (CI checks for drift)
VITE_AUTH_MODE=development VITE_API_BASE_URL=http://localhost:8080 npm run build && npm run e2e   # Playwright against `docker compose --profile app up`
```

Embeddings (ADR 0017, `docs/plans/rag.md`; optional, there is no local emulator). The Polish quality check calls the real Azure OpenAI account with your Azure CLI sign-in (role "Cognitive Services OpenAI User") and is skipped without the variable:

```bash
DOCINTEL_TEST_EMBEDDINGS="$(terraform -chdir=infrastructure/terraform/dev output -raw openai_endpoint)" \
  dotnet run --project tests/IntegrationTests -- -class '*PolishRetrievalTests' -showLiveOutput   # DOCINTEL_TEST_EMBEDDINGS_MODEL compares another deployment
```

The answer quality check (about 35 paid questions, ADR 0018) also needs the chat deployment:

```bash
DOCINTEL_TEST_EMBEDDINGS="$(terraform -chdir=infrastructure/terraform/dev output -raw openai_endpoint)" DOCINTEL_TEST_ANSWERS=gpt-6-luna \
  dotnet run --project tests/IntegrationTests -- -class '*PolishAnswerTests' -showLiveOutput
```

Chat (ADR 0019, ADR 0020; needs the two Azure OpenAI settings and the Cosmos DB emulator, whose key below is public):

```bash
docker compose --profile chat up -d cosmos
DOCINTEL_TEST_COSMOS="AccountEndpoint=https://localhost:8091/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==;DisableServerCertificateValidation=True;" \
  dotnet run --project tests/IntegrationTests -- -class '*CosmosChatStoreTests'
# the API with the chat on: Embeddings:Endpoint, Answers:Model and
dotnet user-secrets set "Chat:Cosmos:ConnectionString" "<as DOCINTEL_TEST_COSMOS>" --project src/DocumentIntelligence.Api
# follow-ups and hidden instructions against the real model (about 6 paid questions), with DOCINTEL_TEST_EMBEDDINGS and DOCINTEL_TEST_ANSWERS as above
dotnet run --project tests/IntegrationTests -- -class '*PolishChatTests' -showLiveOutput
```

MCP server (`src/DocumentIntelligence.Api/Mcp`, tools for AI clients; served only in the Development environment until it has its own Entra ID token):

```bash
dotnet run --project src/DocumentIntelligence.Api -- --environment Development --urls http://localhost:5000   # MCP at http://localhost:5000/mcp; .mcp.json connects Claude Code to it
dotnet run --project tests/IntegrationTests -- -class '*McpServerTests'   # a real MCP client against the API, no database needed
```

- Tools are methods of `DocumentTools` and only read. Their descriptions are what the client's model sees. Only an `McpException` message reaches the client; other errors become a generic message. Keep `ModelContextProtocol.AspNetCore` at 2.4.1 while the solution is on .NET 10 packages.

Health probes and telemetry (ADR 0014):

```bash
curl -i http://localhost:5000/health/live     # API liveness: 200 Healthy, runs no checks
curl -i http://localhost:5000/health/ready    # API readiness: database + Blob; 503 Unhealthy when one fails (details only in the logs)
curl -i http://localhost:5081/health/ready    # worker readiness (+ queue consumer); the worker listens on 5081 locally, ASPNETCORE_HTTP_PORTS (8080) in the container
# telemetry is off unless a destination is set (environment variables or user secrets):
APPLICATIONINSIGHTS_CONNECTION_STRING="<from the Application Insights resource>" dotnet run --project src/DocumentIntelligence.Api
OTEL_EXPORTER_OTLP_ENDPOINT="http://localhost:4317" dotnet run --project src/DocumentIntelligence.Api   # any OTLP collector or dashboard
```

- Upload (`POST /api/documents`): the endpoint reads the multipart body with `MultipartReader` and streams the file to Blob, so text fields must come before the `file` part. Type is checked by content signature (PDF, PNG, JPEG, TIFF), size limit `Uploads:MaxFileSizeBytes` (50 MB). The document row, its `ProcessDocument` outbox row and the optional `Idempotency-Key` commit in one `SaveChanges`; `OutboxDispatcher` (API host) sends outbox rows to the `document-processing` queue right after the commit and on a poll interval (`Outbox:*`). Messages may be sent twice; consumers must be idempotent.
- OCR worker (`Worker.Ocr`, ADR 0008, ADR 0013): `ProcessingQueueConsumer` (Infrastructure) receives `ProcessDocument` with a peek-lock `ServiceBusProcessor`, one message at a time, and calls `ProcessDocumentHandler` (Application). `CommandLineTextExtractor` reads PDF text layers with `pdftotext`, renders pages with fewer than 30 letters/digits (`pdftoppm`, 300 DPI) and recognizes them and images with Tesseract (`tsv` output for word confidences). Low confidence or almost no text → `Failed`/`Unreadable` (`Processing:*`). Idempotency: a message for a Completed/Failed document is skipped; each attempt has a `ProcessingAttemptId` and `Documents.RowVersion` guards concurrent writes, so only the newest attempt stores pages (replaced in the same transaction as the status). Exceptions are retried with back-off (abandon); on delivery `Messaging:Consumer:MaxAttempts` (5, keep ≤ the queue's MaxDeliveryCount) the document fails with `ProcessingError` and the message is dead-lettered. `StuckDocumentSweeper` fails documents Processing longer than `Processing:StuckAfter`.
- Automatic categorisation (PRC-8): `ProcessDocumentHandler` calls the `IDocumentClassifier` port after a successful extraction and applies the result with `Document.ApplyAutomaticCategory`, which never overwrites a user's choice (also re-checked on a fresh copy after a concurrency conflict). Stage 1 implementation: `KeywordDocumentClassifier` (Application) reads the categories on every call (keyword edits apply to the next processed document, CAT-5) and `KeywordScorer` ranks them: word-level, case- and accent-folded like search, a keyword word of 5+ letters drops a final vowel and matches text words starting with it plus at most 4 letters (Polish endings: umowa → umowy, umowie), words under 3 letters match exactly, phrases match within one page. Most distinct keywords wins, then most occurrences; a full tie or no match gives "Other" with confidence 0. Confidence = (1 − 0.5^matched keywords) × winner's share of all occurrences. The Stage 3 AI classifier replaces it behind the same port.
- Embeddings (ADR 0017): port `ITextEmbedder` and `PageChunker` (chunks of at most 1,500 characters, 150 overlap, as offsets into the page text) in `Application/Search`; `OpenAiTextEmbedder` (Infrastructure) calls Azure OpenAI. Registered only when `Embeddings:Endpoint` is set, so consumers must treat `ITextEmbedder` as optional; signs in with `Embeddings:ManagedIdentityClientId`, or the Azure CLI when that is empty (local). `EmbeddingIndexer` (OCR worker, same condition) polls every 15 s for pages of Completed documents whose shadow column `DocumentPages.EmbeddingModel` differs from the configured model and stores one `DocumentChunks` row per chunk (`vector(1536)`, deleted with its page) together with that marker. New, reprocessed and older documents, retries and a model change all take this path; an embedding failure never changes a document. The worker scales to zero, so a long backlog continues when the next message wakes it.
- Telemetry and health (`DocumentIntelligence.ServiceDefaults`, ADR 0014): each host calls `builder.AddServiceDefaults("<service>")` and `app.MapHealthEndpoints()`. Telemetry goes to Application Insights when `APPLICATIONINSIGHTS_CONNECTION_STRING` (or `AzureMonitor:ConnectionString`) is set, with `AzureMonitor:ManagedIdentityClientId` for Entra auth in Azure, and/or to OTLP when `OTEL_EXPORTER_OTLP_ENDPOINT` is set; otherwise nothing is exported. Sampling: distro default 5 traces/s, `AzureMonitor:TracesPerSecond` or `AzureMonitor:SamplingRatio`. `/health/live` runs no checks, `/health/ready` runs all registered checks (`DatabaseHealthCheck`, `BlobStorageHealthCheck`, worker: `ProcessingQueueHealthCheck`, all in Infrastructure); answers carry only the status, never details; both stay anonymous. The document ID is the correlation ID: `DocumentTelemetry` (Infrastructure) names the span tag `docintel.document.id`, the log scope property `DocumentId` and the `DocumentIntelligence.Processing` activity source; `DocumentCorrelationFilter` adds them to `/api/documents/{id}` requests. Log scopes are exported (`customDimensions.DocumentId`).
- API authentication (`Api/Security`, ADR 0015): `AddApiSecurity` picks the scheme (`Authentication:Scheme`; default Entra when `AzureAd:ClientId` is set, Development in the `Development` environment, otherwise startup fails; the Development scheme is refused outside `Development`). One fallback policy for every endpoint: authenticated, `scp` contains `AzureAd:Scopes` (`Documents.ReadWrite`), object ID (`oid`) in `Access:AllowedUsers` (configuration only, requirements Q2). Opt-outs with `AllowAnonymous()`: health probes; the OpenAPI document only in Development. Bad or missing token → 401; wrong scope → 403; not allowlisted → 403 problem "No access to this workspace" with the caller's `userId` (`AccessDeniedResultHandler`). `CurrentUser.GetId` = `oid`. CORS (`Cors:AllowedOrigins`, `http://localhost:5173` in `appsettings.Development.json`) runs before authentication. Tests in `tests/IntegrationTests/Security` issue tokens locally (`EntraTestHost`). App registrations: `infrastructure/terraform/entra-id` (`azuread`, applied by the owner, not CI).
- Adapter configuration (ADR 0012): a connection string wins when set (local emulators); otherwise endpoint plus `ManagedIdentityClientId` (Azure): `Storage:Blob:ServiceUri`, `Messaging:ServiceBus:FullyQualifiedNamespace`, `Sql:Server` (+ `Sql:Database`). Missing settings fail on first use with a message naming the keys. In Azure mode SQL connects with `Sql:ConnectTimeoutSeconds` (60) and EF retries transient errors (`EnableRetryOnFailure`), because the free serverless database pauses when idle and takes up to a minute to resume; there are no explicit transactions, which that execution strategy would refuse.
- Web panel (ADR 0016): typed client generated from `openapi/v1.json` (`openapi-typescript` + `openapi-fetch`), TanStack Query (polls every 3 s while a document is Queued/Processing), React Router (filters, open document, query and highlight in the URL), Tailwind v4 tokens from the mockup in `src/index.css`, phone layout below 760 px. Build-time `VITE_*` settings; `VITE_AUTH_MODE=entra` (MSAL redirect, `sessionStorage`) or `development` (no token, API Development scheme; default only in the dev server). The Ask page (`/ask?q=`) and its menu item appear only when `/api/features` reports `questions`; each question is a paid call, so an answer is cached until sign-out and never refetched on its own. The chat (`components/chat/`, `chat` in `/api/features`) is mounted once in `Shell`, so it survives navigation and closing; its scope is the open document (`/documents/:id`) or all documents. A 403 "No access to this workspace" shows the sign-in failure state with the caller's user ID. The API serializes numbers strictly and declares typed results so the OpenAPI document stays exact; Prettier and editors use 2-space indentation for web files.
- Shared build settings: `Directory.Build.props` (nullable, implicit usings, warnings as errors, `latest-recommended` analyzers, code style enforced in build). Test settings: `tests/Directory.Build.props` (xUnit v3 on Microsoft.Testing.Platform).
- Package versions live only in `Directory.Packages.props` (central package management); `PackageReference` items carry no `Version`.
- CI: `.github/workflows/ci.yml` runs restore, format check, build and test on every pull request and on pushes to `main`, and a web job (Prettier, ESLint, TypeScript, Vitest, build, OpenAPI drift check). Actions are pinned to commit SHAs.
- Images to GHCR (ADR 0009, `docs/deploy/container-images.md`): `.github/workflows/images.yml` builds `api`, `worker-ocr` and `migrations` from `infrastructure/docker/` and pushes `ghcr.io/<owner>/document-intelligence-<image>` on pushes to `main` that touch an image input, on `v*` tags and on manual runs; pull requests that change the workflow only build. Tags: `sha-<full SHA>` (immutable, what deployments use), `main` (moving), semver for `v*` tags; no `latest`. Pushes with `GITHUB_TOKEN` (`packages: write`), BuildKit provenance and SBOM, GitHub Actions cache per image. Packages are private; pulls need a `read:packages` token.
- Full-text search runs `CONTAINS` on `DocumentPages.Text`. The catalog is accent-insensitive, which folds all Polish diacritics including `ł` (spike result, ADR 0003), so search terms are passed as typed. The index uses the Polish word breaker (LCID 1045) and no stoplist. Keep the database's default collation: `FullTextSearchTests` guard the folding. Full-text DDL lives in raw SQL migrations with `suppressTransaction: true`.
- API endpoints are minimal APIs in `src/DocumentIntelligence.Api/Endpoints`, with public contract records in `Contracts/` (enum values mapped to stable strings there). Use cases live in `Application` (`DocumentQueries`, `DocumentCommands`, `ReprocessDocument`, `DocumentContent`, `SearchService`, `CategoryService`); errors are Application exceptions (`NotFoundException`, `RequestValidationException`, `ConflictException`) mapped to problem details by `ApiExceptionHandler`.
- Search by meaning (`GET /api/search?mode=meaning`, `SemanticSearchService`, `SqlSemanticSearchIndex`): embeds the query (10 s limit) and ranks documents by their closest chunk with exact `VECTOR_DISTANCE`, best 20 on one page, no match counts or highlights. Off without `ITextEmbedder` (`GET /api/features` tells clients); off or not answering → `ServiceUnavailableException` → 503, while text search keeps working.
- Questions (`POST /api/questions`, ADR 0018): `QuestionService` merges by-meaning and full-text passages (`IPassageSearch`, best 8), `OpenAiAnswerWriter` (port `IAnswerWriter`) answers from them only, and sources that were not sent are dropped; no valid source → `answer: null`. Document text is untrusted: no tools, passages as JSON data. 60 questions per user and hour (429). Registered only when `Embeddings:Endpoint` and `Answers:Model` are set; otherwise 503 and `questions: false` in `/api/features`.
- Chat (`/api/chats`, `ChatService`, ADR 0019, ADR 0020): `DocumentChatAgent` (port `IChatAgent`, Microsoft Agent Framework over the Responses API, nothing stored by the service) has one read-only tool, `search_documents(query)`; `ChatService` runs the search, fixes the document scope, allows 3 searches per question and drops sources that were not sent. `CosmosChatStore` (port `IChatStore`) keeps one item per chat in the owner's partition (`/userId`), deleted 30 days after the last question. Shares the limit of 60 questions with `/api/questions`. Registered only when `Embeddings:Endpoint`, `Answers:Model` and `Chat:Cosmos:*` are set; otherwise 503 and `chat: false` in `/api/features`. Keep `Microsoft.Agents.AI.OpenAI` at 1.28 while the solution is on .NET 10 packages.
- Global search: `SearchQuery` turns user text into a `CONTAINS` condition (quoted text = phrase, other words ANDed, all on one page; only letters and digits reach SQL, so no full-text operators can be injected). SQL full-text picks and ranks the pages; `TextMatcher` (same case- and accent-folding, `ł` → `l`) finds offsets for match counts, snippets and highlighting.
- Architecture tests (`tests/ArchitectureTests`) enforce ADR 0002: allowed project references per layer, no type-level dependencies across forbidden layers, no engine or vendor SDK namespaces in `Domain` or `Application`. A new project under `src/` fails the tests until it gets a rule in `Layers.cs`.

Azure environment (Terraform, task 13; runbook `docs/deploy/stage-1-azure.md`). Always check the account first:

```bash
az account show --query "{name:name, id:id, user:user.name}" -o table   # must be Subscription 1
terraform fmt -check -recursive infrastructure/terraform                   # formatting check, as in CI
terraform -chdir=infrastructure/terraform/dev init                         # state in stdocinteltf97584f (Entra auth)
terraform -chdir=infrastructure/terraform/dev plan
terraform -chdir=infrastructure/terraform/dev output
# CI: Actions > Infrastructure > Run workflow (main, "apply" ticked) plans and applies over OIDC
# CI: Actions > Deploy > Run workflow (main) deploys the newest main commit with images (migrations, DB users, apps, panel)
```

- Terraform roots: `entra-id` and `bootstrap` are applied once by the owner (local state, git-ignored); `dev` keeps its state in Azure Storage and is applied by the `Infrastructure` workflow in the `dev` GitHub environment (main only) as `docintel-github-deploy`, or by the owner. Non-secret IDs live in `dev/terraform.tfvars`; the only secret is `TF_VAR_ghcr_pull_token` (GitHub secret `GHCR_PULL_TOKEN`). Container app images are ignored by Terraform after creation; the deployment workflow (task 14) sets them. The free SQL database uses `azapi_resource` because azurerm lacks the free-offer arguments.

## Local stack (Docker Compose)

Requires Docker with Compose v2 (Docker Desktop on Windows). Run from the repository root.

```bash
cp .env.example .env                        # once; then set ACCEPT_EULA=Y (SQL Server and emulator licences)
docker compose up -d --build                # first run builds the SQL Server image with FTS (~700 MB download)
./scripts/smoke-local-stack.sh              # or ./scripts/smoke-local-stack.ps1 (PowerShell 7)
docker compose logs -f servicebus           # follow one service
docker compose down                         # stop; data stays in named volumes
docker compose down --volumes               # stop and delete all local data
# the platform itself from its container images (profile "app"): migrations, API on http://localhost:8080, OCR worker
docker compose --profile app up -d --build
./scripts/smoke-app.sh                      # or ./scripts/smoke-app.ps1: upload a PDF, wait for OCR, read text, search
docker compose --profile app down           # the profile is needed to stop the app containers too
```

| Service | Host endpoint | Local connection setting |
|---|---|---|
| SQL Server 2025 + Full-Text Search (`sqlserver`) | `localhost,1433` | `Server=localhost,1433;Database=DocumentIntelligence;User ID=sa;Password=<MSSQL_SA_PASSWORD>;Encrypt=True;TrustServerCertificate=True` |
| Azurite, Blob only (`azurite`) | `http://127.0.0.1:10000` | `UseDevelopmentStorage=true` |
| Service Bus emulator (`servicebus`), queue `document-processing` | AMQP `localhost:5672`, health and management `http://localhost:5300` | `Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;` (administration client: `sb://localhost:5300`) |
| Cosmos DB emulator (`cosmos`), profile `chat` | `https://localhost:8091` (self-signed certificate) | `DOCINTEL_TEST_COSMOS` under Build and test |

- The `DocumentIntelligence` database is created by the EF Core migrations (`dotnet ef database update`, see Build and test).
- Container images (Stage 1 task 11), Dockerfiles in `infrastructure/docker/`, built from the repository root: `api` (chiseled `aspnet` "extra" image with ICU, which `Microsoft.Data.SqlClient` needs; no shell; port 8080), `worker-ocr` (full `aspnet` image plus Tesseract and Poppler from apt) and `migrations` (EF Core migrations bundle; reads `ConnectionStrings__DocumentIntelligence` or takes `--connection`; also the one-off migration step of the deployment). All run as the non-root app user (UID 1654); base images are pinned by digest, so bump tag and digest together. In the `app` profile the API runs with `ASPNETCORE_ENVIRONMENT=Development` (Development auth scheme, no tokens needed) and the containers reach the emulators by service name (`sqlserver`, `azurite`, `servicebus`); the settings are in `x-app-settings` in `docker-compose.yml`, and the API and worker start once `migrations` has exited successfully.
- Ports bind to `127.0.0.1` only and can be changed in `.env`. The connection settings are for the local emulators only and go in user secrets or environment variables, never in `appsettings.json`; Azure uses managed identities (ADR 0012).
- The SQL image (`infrastructure/docker/sqlserver/Dockerfile`) pins the base image tag and the `mssql-server`/`mssql-server-fts` package build together; bump them together as the Dockerfile describes.
- The Service Bus emulator keeps its state in the same SQL Server container (databases `SbGatewayDatabase`, `SbMessageContainerDatabase*`). Queues are declared in `infrastructure/docker/servicebus-emulator/Config.json` (the emulator accepts only the namespace name `sbemulatorns`) and created when the emulator starts, so restart it after editing (`docker compose restart servicebus`).
- CI: `.github/workflows/local-stack.yml` builds the stack, runs both smoke scripts (and, in the app-images job, the panel's Playwright test) and then the integration tests against it (with `DOCINTEL_REQUIRE_SQL=true`, so a missing database fails instead of skipping) when the stack, `src/` or the integration tests change.

## Tech rules

- **Backend: C# / .NET 10 only.** ASP.NET Core for the API, .NET Worker Services for background processing, Azure Functions (.NET isolated) where serverless fits. No Python in this repo.
- **Frontend: React + TypeScript + Tailwind CSS** (Vite build), hosted on **Azure Static Web Apps (Free plan)**. A simple admin panel: sign in, upload documents, see their processing status and extracted text, search. It is just another API client: it calls the public API like the CRM does, with no private endpoints.
- **Auth:** users sign in with Microsoft Entra ID (MSAL in React). The SPA calls the Container Apps API directly with a bearer token; the API validates JWTs and allows the SPA origin via CORS. Do not rely on Static Web Apps built-in auth or a linked backend: linking a Container App to Static Web Apps needs the Standard plan. External clients (CRM) use the same token-based auth (client credentials).
- **Azure SQL Database (free tier)** is the primary store: metadata, OCR text, full-text search, and later the native `vector` type for embeddings. No PostgreSQL. EF Core with the SQL Server provider.
- The free tier is serverless General Purpose with a monthly allowance (100,000 vCore seconds, 32 GB data per database) and pauses when it runs out. Open connections stop auto-pause and burn vCore seconds, so do not keep the app connected to Azure SQL when idle; develop against the local container.
- **Managed identity from Stage 1 (ADR 0012).** The API and each worker get their own user-assigned managed identity with RBAC roles at the narrowest scope (Blob container, Service Bus queue, SQL database roles). Azure SQL uses Entra authentication only. No connection strings, account keys, SAS keys or SQL passwords for Azure resources in Azure; locally the emulators use connection strings. Inbound calls are still authenticated with the API app registration (see Auth).
- Infrastructure as code: Terraform. CI/CD: GitHub Actions.
- Local development runs on **Docker Compose** (SQL Server 2025 container with full-text search, Azurite for Blob, Service Bus emulator, etc.). Azure resources are created only for a concrete exercise or deployment and torn down afterwards.
- **Hosting: Azure Container Apps from Stage 1.** The API and every worker run as separate container apps in one Container Apps environment on the Consumption profile. The API has HTTP ingress; workers have no ingress and scale on queue length (KEDA scale rule for Service Bus), with min replicas = 0 so idle apps cost nothing. Each app gets its own Dockerfile in `infrastructure/docker/`.
- When using an Azure SDK or .NET API, check the current Microsoft Learn docs rather than relying on memory.
- **Azure subscription: always `Subscription 1` (ID `97584fee-0207-41e6-b614-a4692178600c`), the owner's personal account.** The owner's machine is also signed in to other tenants and subscriptions (Legisratios) that must never be used for this project. Details in `docs/deploy/README.md`. Before any `az` or Terraform command, check `az account show --query "{name:name, id:id}"` and switch with `az account set --subscription 97584fee-0207-41e6-b614-a4692178600c` if needed. Terraform pins the subscription ID in the provider configuration; CI uses the same ID (ADR 0011).

## React components (web panel)

Build every screen in `src/DocumentIntelligence.Web` from blocks: a page composes components, and a component composes its own subcomponents. Apply this to new code and to the parts of existing files you change; do not refactor untouched screens in the same pull request.

**Layers**

| Layer | Where | Does |
|---|---|---|
| Page | `src/pages/<Name>Page.tsx` | One per route. Reads the URL, calls the query hooks, picks the loading, error, empty or data state, and composes components. Little markup of its own. |
| Feature component | `src/components/<feature>/` (e.g. `documents/DocumentTable.tsx`) | One part of a screen that knows the domain (`DocumentFilters`, `DocumentTable`, `ExtractedText`). |
| Subcomponent | Same file as its parent, not exported; own file in the same feature folder once it is reused, has its own state or effects, or makes the parent hard to read | One piece of its parent (`DocumentRow` in `DocumentTable`). |
| Shared UI block | `src/components/` (e.g. `Chips`, `StatusStamp`) | Reusable look and behavior with no API calls or routing; everything comes in through props. |

**When to extract**

- The markup is a part you can name (filters, table, pagination, failure notice), even if it is used once.
- The same markup or class list appears a second time: reuse or extract it instead of copying. First check `src/components/` and the classes in `src/index.css` (`btn`, `btn-primary`, `btn-danger`, `field`, `label`, `card`, `sheet`).
- A part has its own state, effect or mutation: move that state down into it.
- A component passes about 150 lines, or a comment is needed to mark its sections.
- Do not extract a wrapper around one or two elements that adds no name, behavior or reuse, and do not add props for uses that do not exist yet.

**How to write a block**

- One responsibility, a name that says what it shows, and small typed props: pass the data it needs and callbacks named `on<Event>`. Use generated API types from `src/api/types.ts`; do not redeclare them.
- Prefer composition (`children`) to a growing list of boolean flags. When a parent only forwards props through several levels, compose the child higher up instead.
- Keep state in the lowest component that needs it; share it by lifting it to the closest common parent. Filters, paging and the open document stay in the URL, server data stays in TanStack Query. Never copy either into `useState`.
- Declare components at module level, never inside another component: a nested definition is a new type on every render and loses its state.
- Logic without markup goes to a `use<Name>` hook next to its component, pure functions to `src/lib/`, API calls to `src/api/`. A `.tsx` file exports only components (ESLint `react-refresh`), so hooks and contexts get their own `.ts` file, like `toast.ts` next to `Toasts.tsx`.
- Each block keeps its own accessibility (labels, roles, focus) and its phone layout.
- Test behavior through the screen (`src/App.test.tsx`, `renderApp`); add a separate component test when a block has logic of its own or is reused.

Example: the target split of the documents screen (today most of it is still in `DocumentsPage.tsx`; extract a block when you change that part).

```
DocumentsPage                 URL params, queries, which state to show
├─ DocumentFilters            category and status
│  └─ Chips                   shared UI block
├─ DocumentTable              columns and sorting
│  └─ DocumentRow             one document
│     ├─ StatusStamp          shared UI block
│     └─ DocumentRowActions   download, process again, delete
└─ Pagination                 shared UI block
```

## Target architecture (end state, not day one)

```
Web panel (React, Static Web Apps) ─┐
Clients (CRM, ...) ─────────────────┴─► Document Intelligence API (ASP.NET Core, .NET 10)
                         upload · metadata · processing requests
                         search · results · extracted data · AI summaries
                              │
          ┌───────────────────┼─────────────────────────┐
          ▼                   ▼                         ▼
   Azure Blob Storage   Azure Service Bus         Azure SQL Database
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
                 Azure AI Search / Azure SQL vector: semantic and vector search
```

Start as a **modular monolith** in code, deployed as two container apps: the API and the OCR worker. Split further components into separate deployables only when there is a reason to.

## Roadmap

Every stage ends with working functionality.

1. **Document Processing MVP** (current). React admin panel on Static Web Apps with Entra ID sign-in, .NET 10 Web API and OCR worker hosted on Azure Container Apps, Blob Storage, Azure SQL Database, Service Bus, background worker, Tesseract / Azure Document Intelligence, full-text search, managed identities with RBAC for all Azure resource access.
   *Done when:* a signed-in user uploads a PDF in the panel and can search for any phrase in its content.
2. **Event-driven architecture.** Event Grid, Azure Functions, Service Bus queues per consumer (Basic tier; topics/subscriptions as a Standard lab, ADR 0010), dead-letter queue, retry policies, idempotency.
   *Done when:* processing survives failures and heavy load.
3. **AI and RAG.** Embeddings, Azure SQL vector search, Cosmos DB for NoSQL, Change Feed Processor, Azure Managed Redis, semantic search, RAG with metadata filtering.
   *Done when:* you ask about document content and get an answer citing source pages.
4. **Scaling and container platform depth.** ACR and ACR Tasks (lab; the product stays on GHCR, ADR 0009), KEDA tuning, revisions and traffic splitting, Container Apps jobs, AKS and Kubernetes manifests (lab). Basic Container Apps hosting already exists from Stage 1.
   *Done when:* document processing scales automatically.
5. **Security and observability.** Key Vault (GHCR pull token and any remaining secrets), App Configuration, narrower deployment rights, OpenTelemetry, Application Insights, Log Analytics and KQL.
   *Done when:* production-grade access control and full diagnostics.

## Repository layout: what goes where

The top-level folders exist; each has a README describing its contents. .NET projects are created when their stage starts, not ahead of time.

```
src/                         production code, one folder per .NET project
  DocumentIntelligence.Api/            public REST API (upload, status, text, search, analysis)
  DocumentIntelligence.Web/            React + TypeScript + Tailwind admin panel (Static Web Apps)
  DocumentIntelligence.Application/    use cases, commands/queries, ports (interfaces)
  DocumentIntelligence.Domain/         entities, value objects, domain events; no dependencies
  DocumentIntelligence.Infrastructure/ adapters: Azure SQL, Blob, Service Bus, OCR engines, LLMs
  DocumentIntelligence.ServiceDefaults/ host defaults shared by API and workers: telemetry, health endpoints
  DocumentIntelligence.Worker.Ocr/     OCR worker (stage 1)
  DocumentIntelligence.Worker.Ai/      classification, extraction, embeddings (stage 3)
  DocumentIntelligence.Worker.Indexing/ full-text and vector indexing (stage 3)
  DocumentIntelligence.Functions/      Azure Functions, Event Grid / Blob triggers (stage 2)
tests/
  UnitTests/                 domain and application logic, no I/O
  IntegrationTests/          API and adapters against Docker Compose services
  ArchitectureTests/         layer-boundary rules
infrastructure/
  terraform/                 Azure resources as code
  docker/                    Dockerfiles for API and workers; local SQL Server image, emulator config
  kubernetes/                AKS manifests (stage 4, lab only)
docs/
  requirements/              what the platform must do: features, client needs, acceptance criteria, NFRs
  design/                    how it is built: SAD, diagrams, API contracts, data model, events
  adr/                       Architecture Decision Records, NNNN-short-title.md
  plans/                     implementation plans per stage or feature, written before the work
  deploy/                    Azure setup, environments, runbooks, cost notes
  business/                  positioning, clients, offer, pricing
  ai-200/                    AI-200 learning backlog, skills mapped to features
docker-compose.yml           local dev stack: SQL Server 2025 + FTS, Azurite, Service Bus emulator
.env.example                 settings for docker-compose.yml (copy to .env)
scripts/                     developer scripts (local stack smoke test)
```

Where to put new material:
- A new requirement or change in scope: `docs/requirements/`, then update `docs/design/` if the design changes.
- A choice between alternatives (engine, store, hosting, pattern): an ADR in `docs/adr/`.
- Before a stage or a larger feature: a plan in `docs/plans/`.
- Anything about provisioning or running in Azure: `docs/deploy/` and `infrastructure/`.

Dependency direction: `Api` / workers → `Application` → `Domain`; `Infrastructure` implements `Application` abstractions. `Domain` references nothing else. `ServiceDefaults` references no other project; only the hosts reference it. Engine-specific code (Tesseract, Azure Document Intelligence, LLM providers) lives in `Infrastructure` behind interfaces.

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

When choosing a service or SKU, pick the **cheapest option that is still sufficient to work**: free tiers first (Azure SQL Database free tier, Document Intelligence F0, Container Apps consumption plan, Functions Flex Consumption), then Basic/Standard or consumption/serverless pricing. Go higher only when a measured limit or a required feature forces it, and note the reason (in an ADR for anything non-trivial). In Terraform, make the SKU a variable with the cheap value as the default.

| Service | When |
|---|---|
| Blob Storage, Azure SQL Database (free tier) | From the start |
| Application Insights | Already in the MVP |
| Azure Document Intelligence | As needed |
| Service Bus | Basic tier from Stage 1, queues only (ADR 0010); emulator locally. Topics and other Standard features only in a short lab |
| Cosmos DB | Free tier, for chats (ADR 0020) |
| Azure Managed Redis | Stage 3 |
| Container Apps (Consumption, scale to zero) | Stage 1 |
| Static Web Apps (Free plan) | Stage 1 |
| Microsoft Entra ID app registrations | Stage 1 (free) |
| Managed identities and RBAC role assignments | Stage 1 (free, ADR 0012) |
| Container registry | GitHub Container Registry (free) in all stages (ADR 0009); ACR only in a short Stage 4 lab |
| AKS | Lab exercises only |
| Key Vault | Stage 5 |

## Two backlogs

- **Product backlog**: platform features.
- **AI-200 learning backlog**: exam skills practised while building those features (ACR, Container Apps, KEDA, AKS, Cosmos DB + Change Feed, vector search, Redis, Service Bus, Event Grid, Functions, Key Vault, App Configuration, OpenTelemetry, KQL). Notes go in `docs/ai-200/`.

AI-200 also expects basic Python; that is learned separately and stays out of this repo.

## Conventions

- Never push to `main`. Work on a branch and open a pull request.
- Record significant architecture decisions as ADRs in `docs/adr/`.
- Add tests with behavior changes: unit tests for domain/application logic, integration tests against Docker Compose services, architecture tests to enforce layer boundaries.
- Message handlers must be idempotent; assume at-least-once delivery.
- No secrets in the repo. Use user secrets / environment variables locally; in Azure, managed identity for Azure resources from Stage 1 and Key Vault for the few remaining secrets from Stage 5.
- Repo files are written in English.
