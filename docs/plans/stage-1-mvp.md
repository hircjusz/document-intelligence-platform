# Stage 1 plan: Document Processing MVP

**Goal:** a signed-in user uploads a PDF in the panel and can search for any phrase in its content.

**Inputs:** [requirements](../requirements/stage-1-mvp.md), [non-functional requirements](../requirements/non-functional.md), ADRs [0001](../adr/0001-standalone-platform-with-public-api.md)–[0012](../adr/0012-managed-identity-from-stage-1.md), accepted panel mockup, Impeccable critique (`.impeccable/critique/`).

**How to read this plan:** tasks are in the order they should be done. Each task ends with something that works and is merged through its own pull request. Requirement IDs in brackets say what the task delivers. Commands are added to CLAUDE.md as soon as the task that creates them is merged.

## Open questions to settle early

| # | Question | Recommendation | Needed by |
|---|---|---|---|
| Q-A | Which queue does the worker use **in Azure** in Stage 1? | **Decided:** Service Bus Basic from Stage 1 and beyond, queues only ([ADR 0010](../adr/0010-service-bus-basic-queue-in-stage-1.md)). | Task 13 |
| Q-B | Which container registry? | **Decided:** GHCR in all stages; ACR only in a Stage 4 lab ([ADR 0009](../adr/0009-container-registry-ghcr.md)). | Task 12 |
| Q-E | How do the apps authenticate to Blob, Service Bus and Azure SQL in Azure? | **Decided:** user-assigned managed identity per container app with RBAC, Entra-only SQL; no connection strings ([ADR 0012](../adr/0012-managed-identity-from-stage-1.md)). | Task 4 |
| Q-C | UI language (requirements Q1). | English UI for Stage 1. | Task 10 |
| Q-D | Allowlist management (requirements Q2). | Configuration only. | Task 9 |

## Tasks

### 1. Solution skeleton and CI

- Create the .NET 10 solution: `Domain`, `Application`, `Infrastructure`, `Api`, `Worker.Ocr`, and test projects `UnitTests`, `IntegrationTests`, `ArchitectureTests`.
- `Directory.Build.props` (nullable, warnings as errors, analyzers), central package management, `.editorconfig`.
- Architecture tests for the dependency rules in ADR 0002. [NFR-MNT-1]
- GitHub Actions workflow: restore, build, test on every pull request. [NFR-MNT-3]
- Record build and test commands in CLAUDE.md.

**Done when:** CI is green on an empty-but-layered solution and an architecture test fails if `Domain` references `Infrastructure`.

### 2. Local stack (Docker Compose)

- `docker-compose.yml` with:
  - SQL Server 2025 built from a small Dockerfile that adds `mssql-server-fts` (the stock image has no Full-Text Search) [ADR 0003];
  - Azurite (Blob);
  - Service Bus emulator (with its configuration file declaring the `document-processing` queue).
- `.env.example` with non-secret defaults; real values via user secrets. Emulators use connection strings locally; Azure uses managed identity instead (ADR 0012).
- Record `docker compose up` and connection settings in CLAUDE.md. [NFR-OPS-4]

**Done when:** `docker compose up` starts all services and a smoke script confirms full-text is installed (`SELECT SERVERPROPERTY('IsFullTextInstalled')` returns 1).

### 3. Domain model and database

- Domain: `Document` (title, original file name, content type, size, language, tags, status, failure reason, category + source + confidence, uploaded by/at, soft-delete flag), `DocumentPage` (page number, text; no folded text needed, see the spike below), `Category` (name, keywords, built-in flag).
- Status transitions as domain rules with unit tests. [PRC-2]
- EF Core `DbContext`, configurations, first migration; seed categories. [CAT-4]
- Full-text catalog `WITH ACCENT_SENSITIVITY = OFF` and full-text index on page text (raw SQL in migration).
- **Diacritics spike:** integration test that "platnosci" finds "płatności" and "zolw" finds "żółw". If `ł` is not folded, add the folded-text column and query it. [SRCH-3]
  - Result: the accent-insensitive catalog folds `ł` too, so no folded-text column was added (ADR 0003).

**Done when:** migrations apply to the local container; the diacritics test passes.

### 4. Upload endpoint

- `POST /api/documents` (multipart, streaming to Blob, title required, optional category, tags, language, `Idempotency-Key`). [UPL-5, UPL-7]
- Validation by content signature and size (50 MB; raise Kestrel and form limits). [UPL-4, NFR-SEC-4]
- Save document row and enqueue `ProcessDocument` atomically via an outbox table and a background dispatcher. [NFR-REL-3]
- Problem details for errors; OpenAPI document generated. [Section 11]
- Blob, Service Bus and SQL adapters accept either a connection string (local emulators) or an endpoint plus a `TokenCredential` (`ManagedIdentityCredential` with an explicit client ID in Azure); unit tests cover the configuration switch. [NFR-SEC-7]
- Integration tests against the Compose stack.

**Done when:** uploading a PDF locally returns `202`, the blob exists, the row is Queued and a message is on the queue.

Result: the endpoint streams the file part with `MultipartReader` (text fields must precede the file), checks the signature, and saves the document, its `ProcessDocument` outbox row and the `Idempotency-Key` in one transaction; an outbox dispatcher in the API host sends to the queue. Ports `IDocumentFileStore`, `IProcessingRequests`, `IDocumentRepository` and `IUnitOfWork` are shared with task 7. SQL in Azure uses `Authentication=Active Directory Managed Identity` with the client ID in the connection string (SqlClient obtains the token), rather than a `TokenCredential` object.

### 5. OCR worker

- Spike (time-boxed): choose PDF text-layer extraction, PDF rasterisation and Tesseract binding for .NET on Linux; note the choice here or in an ADR. [ADR 0008]
  - Result: Poppler (`pdfinfo`, `pdftotext`, `pdftoppm`) and the `tesseract` CLI from the Ubuntu packages, run as child processes; no OCR or PDF NuGet package in production code. [ADR 0013]
- `ITextExtractor` port in `Application`; Tesseract adapter in `Infrastructure` (`pol`, `eng`). [PRC-1, PRC-3]
- Worker: receive message, set Processing, extract per page, store pages, set Completed/Failed with neutral reasons; confidence threshold for `Unreadable`. [PRC-2, PRC-4]
- Idempotency (processing attempt ID; replace pages in one transaction), retries, dead-letter on exhaustion. [PRC-5, PRC-6, NFR-REL-1]
- Stuck-document sweeper. [NFR-REL-2]
- Worker Dockerfile with Tesseract and language data.
- Same credential switch as task 4 for Blob, Service Bus and SQL. [NFR-SEC-7]
- Test fixtures: a text PDF, a scanned PDF, a PNG, a blurred scan (generated by the test, no real personal documents).

**Done when:** the four fixtures end with the expected statuses and text in an integration test.

### 6. Automatic categorisation (keyword scorer)

- `IDocumentClassifier` port; keyword scorer implementation with confidence; "Other" fallback; never overwrite a user-set category. [PRC-8]
- Called by the worker after text extraction.

**Done when:** unit tests cover match, tie, no match and user-set cases.

### 7. Read, manage and search endpoints

- `GET /api/documents` with filters, sort, paging and counts. [DOC-1–DOC-4, DOC-9]
- `GET /api/documents/{id}`, `/status`, `/text`, `/content`, `/search`. [DET-1, DET-2, DET-5]
- `PATCH`, `POST /reprocess`, `DELETE` (soft) and `POST /restore`. [DET-3, PRC-7, DOC-8]
- `GET /api/search` with page numbers, match counts, snippets, phrase queries and category filter. [SRCH-1–SRCH-5]
- Categories CRUD with "Other" protection and reassignment on delete. [CAT-1–CAT-3]
- Analysis endpoint reserved (`501`).

**Done when:** integration tests cover every endpoint, including soft-delete exclusion from search.

### 8. Telemetry and health

- Health endpoints for API and worker. [NFR-OPS-3]
- Structured logging with a document correlation ID across API → queue → worker. [NFR-OPS-1]
- Application Insights wiring with sampling, off by default locally. [NFR-OPS-2]

### 9. Authentication

- Entra ID app registrations (API with scope, SPA public client), documented in `docs/deploy/entra-id.md`; created by Terraform (`azuread` provider) or by hand with the steps recorded.
- API: `Microsoft.Identity.Web` JWT validation, scope policy, allowlist check returning `403`, CORS for panel origins. [AUTH-2, AUTH-3, NFR-SEC-1, NFR-SEC-2]
- Integration tests with locally issued test tokens.

- Delivered: `Api/Security` (Entra ID via `Microsoft.Identity.Web`, a Development scheme for local work, allowlist in `Access:AllowedUsers`, CORS), app registrations in `infrastructure/terraform/entra-id` (applied by the owner), runbook [docs/deploy/entra-id.md](../deploy/entra-id.md), [ADR 0015](../adr/0015-api-authentication-modes-and-allowlist.md).

**Done when:** endpoints reject missing/foreign tokens and non-allowlisted users; the health probe stays anonymous.

### 10. Web panel

Build in `src/DocumentIntelligence.Web/` (Vite, React, TypeScript, Tailwind), using the mockup as the visual reference and fixing the critique's P1 findings along the way.

1. Scaffold, design tokens (colours, IBM Plex fonts, badge styles), lint and Vitest in CI; typed API client generated from the OpenAPI document.
2. MSAL sign-in, access-denied state, sign-out. [AUTH-1, AUTH-2, AUTH-4, AUTH-5]
3. Documents list: sort, status and category filters, row menu, empty state, polling while processing, delete with Undo. [DOC-1–DOC-10]
4. Upload dialog: multiple files, title, category per file, tags, language, validation, skipped-file toast, page-wide drop overlay. [UPL-1–UPL-6]
5. Details panel: metadata, per-page text, category change, failure view with advice, hit highlighting. [DET-1–DET-5]
6. Search: header bar behaviour (Enter/typing, `×`, Esc), results with page and match counts, category chips, zero-results help. [SRCH-1, SRCH-2, SRCH-5, SRCH-6]
7. Categories screen. [CAT-1–CAT-3]
8. Phone layout. [MOB-1]
9. Accessibility pass against NFR-UX-1–NFR-UX-5.

**Done when:** the full flow works against the local stack in a browser, and an automated end-to-end test (Playwright) covers sign-in (test auth), upload, wait for Completed, search, open hit.

- Delivered: `src/DocumentIntelligence.Web` ([README](../../src/DocumentIntelligence.Web/README.md), [ADR 0016](../adr/0016-web-panel-client-and-configuration.md)); lint, type check, Vitest and an OpenAPI drift check in `ci.yml`; the Playwright test against the Compose `app` profile in `local-stack.yml`.

### 11. Container images

- Dockerfiles in `infrastructure/docker/` for `api` and `worker-ocr` (multi-stage, non-root, pinned base images). [NFR-SEC-6]
- Images run in the Compose stack as an option (`docker compose --profile app up`).

### 12. Registry and build pipeline

- GitHub Actions builds and pushes images to GHCR tagged with the commit SHA on merge to `main`. [ADR 0009]
- Delivered: `.github/workflows/images.yml` pushes `api`, `worker-ocr` and `migrations` with `sha-<full SHA>` and `main` tags (plus version tags for `v*` git tags), with provenance and SBOM; see [docs/deploy/container-images.md](../deploy/container-images.md).

**Done when:** a merge to `main` that changes an image input leaves all three images in GHCR under its `sha-` tag.

### 13. Azure infrastructure (Terraform)

- Deployment identity: app registration with OIDC federated credentials for this repository and a `dev` GitHub environment with manual approval; no client secret ([ADR 0011](../adr/0011-github-actions-oidc-to-azure.md)).
- Subscription pinned to `Subscription 1` (`97584fee-0207-41e6-b614-a4692178600c`) in the `azurerm` provider and in the workflows; never rely on the local `az` default ([docs/deploy](../deploy/README.md)).
- Remote state in a storage account (documented bootstrap).
- Resource group, Storage account (Blob, private containers), Azure SQL logical server + database on the **free offer**, Service Bus Basic namespace with the `document-processing` queue (ADR 0010), Log Analytics workspace + Application Insights, Container Apps environment (Consumption), `api` app (ingress, min 0) and `worker-ocr` app (no ingress, min 0, KEDA queue rule), Static Web App (Free).
- Managed identities and RBAC ([ADR 0012](../adr/0012-managed-identity-from-stage-1.md)): [NFR-SEC-7]
  - user-assigned identities `id-docintel-api` and `id-docintel-worker-ocr`, attached to their container apps, client IDs passed as environment variables;
  - role assignments: API gets Storage Blob Data Contributor on the documents container and Azure Service Bus Data Sender on the queue; worker gets Storage Blob Data Reader and Azure Service Bus Data Receiver;
  - worker KEDA scale rule authenticates with the worker identity and its Data Receiver role (no Data Owner);
  - Azure SQL logical server with Entra-only authentication; Entra admin is a group holding the owner and the deployment identity;
  - deployment identity gets a role-assignment right on the resource group, constrained to these roles where possible;
  - no storage account keys, Service Bus SAS rules or SQL passwords are read into app configuration (consider `shared_access_key_enabled = false` on the storage account once Terraform's own access does not need keys).
- All SKUs as variables with cheap defaults. [NFR-COST-3]
- Outputs consumed by the deploy workflow.
- `docs/deploy/stage-1-azure.md`: create, deploy, tear down, expected costs. [NFR-OPS-5]

- Delivered: roots `infrastructure/terraform/entra-id` (deployment identity `docintel-github-deploy`, SQL admin group), `bootstrap` (state storage `stdocinteltf97584f`, `rg-docintel-dev`, deployment rights with a role-assignment condition) and `dev`; workflow `.github/workflows/infrastructure.yml` (validate on pull requests, plan on `main`, apply on a manual run in the `dev` environment); runbook [docs/deploy/stage-1-azure.md](../deploy/stage-1-azure.md). The free SQL database is created with `azapi` (azurerm has no free-offer arguments). Required reviewers on the `dev` environment need a paid GitHub plan for private repositories, so the manual run is the approval gate. Apps start with a placeholder image; task 14 deploys the GHCR images.

**Done when:** `terraform apply` from a clean subscription produces a working environment, the container apps hold no Azure resource keys or connection strings (only the GHCR pull token as a secret), and `terraform destroy` removes it.

### 14. Deployment pipeline

- Workflows log in with `azure/login` over OIDC (ADR 0011); `terraform plan` on pull requests, `apply` after approval.
- Workflow: apply EF migrations (as a one-off step, signed in as the deployment identity, which is in the SQL Entra admin group), update container app images, deploy the panel to Static Web Apps.
- The migration step also creates the database users for the two app identities idempotently (`CREATE USER [...] WITH SID = <client id>, TYPE = E` if not present) and adds them to `db_datareader` and `db_datawriter`. If the SID form is refused, give the SQL server an identity with the Directory Readers role and use `FROM EXTERNAL PROVIDER`. [NFR-SEC-7]
- Manual approval before applying to Azure; deployments only when an Azure environment exists.
- Delivered: `.github/workflows/deploy.yml` (manual run on `main` in the `dev` environment): temporary SQL firewall rule for the runner, the `migrations` image signed in as the deployment identity through workload identity federation, database users with `WITH SID, TYPE = E`, `az containerapp update` to the `sha-` images, panel build and upload to Static Web Apps. Terraform plan on pull requests was left out: pull request jobs get no Azure access (the federated credential trusts only the `dev` environment), so PRs run fmt and validate and `main` runs the plan. Health probes on both apps; see [docs/deploy/stage-1-azure.md](../deploy/stage-1-azure.md#deploy-a-build).

### 15. Azure Document Intelligence adapter

- Second `ITextExtractor` adapter using the Azure Document Intelligence SDK (Read model), selected by configuration, authenticated with the worker's managed identity (Cognitive Services User role; the resource needs a custom subdomain for Entra auth), not an API key; F0 limits handled without silent truncation (fallback to Tesseract or `TooLarge`). [ADR 0008]
- Comparison notes on the fixtures in `docs/ai-200/`.

### 16. Stage acceptance

- On the deployed environment: sign in, upload a multi-page PDF, wait for Completed, search a phrase from page 2+, open the hit. [SRCH-7]
- Check idle cost after 48 h with no use (scale to zero, SQL auto-paused). [NFR-COST-1, NFR-COST-2]
- Tear down or keep, per the runbook; update CLAUDE.md "Current state" to Stage 2.

## Expected Azure footprint and cost (Stage 1)

| Resource | SKU / plan | Expected monthly cost when lightly used |
|---|---|---|
| Container Apps environment + 2 apps | Consumption, min replicas 0 | Within free grant |
| Static Web Apps | Free | 0 |
| Azure SQL Database | Free offer (serverless GP) | 0 within allowance |
| Storage account (Blob) | Standard LRS, Hot | Cents for a few GB |
| Queue | Service Bus Basic (ADR 0010) | Cents |
| Application Insights / Log Analytics | Pay-as-you-go, sampling on | 0 within the free ingestion allowance |
| Document Intelligence | F0 | 0 |
| Entra ID app registrations | Free | 0 |
| Managed identities and role assignments | Free | 0 |
| Registry | GHCR | 0 |

Prices change; check the Azure pricing pages before provisioning and note the date in `docs/deploy/`.

## Risks

| Risk | Mitigation |
|---|---|
| SQL full-text does not fold `ł` | Task 3 spike: it does on SQL Server 2025 with the default collation; integration tests guard it; folded-text column is the fallback (ADR 0003). |
| Tesseract quality on poor scans | Confidence threshold, clear failure advice, Document Intelligence adapter for comparison. |
| Free-tier SQL pauses mid-month | Develop locally; monitor vCore-second usage; document the upgrade path. |
| 50 MB uploads through the API | Streaming upload, raised limits; direct-to-Blob SAS upload is a later option if needed. |
| Cold starts feel slow | Loading states; acceptable for an admin panel. |
| RBAC role assignments take time to propagate after a fresh `terraform apply` | User-assigned identities and roles are created before the apps; worker retries; runbook notes the delay. |
| Creating SQL users for managed identities from Actions needs a Graph lookup | `CREATE USER ... WITH SID, TYPE = E` avoids it; fallback is Directory Readers for the server identity. |
