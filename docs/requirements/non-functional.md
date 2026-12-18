# Non-functional requirements

Apply to every stage unless a row names one. IDs are referenced from plans and tests.

## Security

| ID | Requirement |
|---|---|
| NFR-SEC-1 | All traffic over HTTPS. The API validates JWT issuer, audience, signature, expiry and scope on every request except the health probe (ADR 0006). |
| NFR-SEC-2 | CORS allows only the panel origins (Static Web Apps host, `http://localhost:5173` in development). |
| NFR-SEC-3 | No secrets in the repository. Locally: user secrets and environment variables (emulator connection strings). In Azure from Stage 1: no secrets for Azure resources at all (NFR-SEC-7); the only Container Apps secret is the GHCR pull token, which moves to Key Vault in Stage 5. GitHub Actions authenticates with OIDC and holds no Azure secret (ADR 0011). |
| NFR-SEC-7 | From Stage 1, the API and workers reach Blob Storage, Service Bus, Azure SQL Database and Document Intelligence with a user-assigned managed identity per container app and RBAC roles at the narrowest scope (container, queue, database roles). Azure SQL allows Microsoft Entra authentication only. No account keys, SAS keys, SQL passwords or connection-string secrets are deployed (ADR 0012). |
| NFR-SEC-4 | Uploaded files are validated by content signature and size; they are never executed or rendered server-side except by the extraction pipeline. Blob containers are private; downloads go through the API. |
| NFR-SEC-5 | Error responses carry no stack traces, SQL, engine names or internal identifiers beyond the document ID. |
| NFR-SEC-6 | Dependencies and base images are pinned and updated through pull requests; GitHub Actions are pinned to commit SHAs. |

## Performance and capacity (Stage 1 targets)

| ID | Requirement |
|---|---|
| NFR-PERF-1 | `POST /api/documents` acknowledges within 2 s for a 10 MB file, excluding network transfer time. Files up to 50 MB are streamed, not buffered in memory. |
| NFR-PERF-2 | A 10-page scanned PDF is processed within 2 minutes on one worker replica (0.5–1 vCPU). |
| NFR-PERF-3 | Search over 1,000 documents (about 10,000 pages) answers within 1 s at the database. |
| NFR-PERF-4 | Cold start after scale-to-zero: first API response within 15 s; the panel shows a loading state meanwhile. |

## Reliability

| ID | Requirement |
|---|---|
| NFR-REL-1 | Message handlers are idempotent; delivery is assumed at least once. |
| NFR-REL-2 | A document is never left in `Processing` forever: a stuck-document check moves documents older than a configurable timeout back to the queue or to `Failed`. |
| NFR-REL-3 | Upload is consistent: if the processing message cannot be sent, the document is not reported as Queued (transactional outbox or equivalent). |
| NFR-REL-4 | Stage 2 hardens this further (dead-letter handling, retry policies, load). |

## Cost

| ID | Requirement |
|---|---|
| NFR-COST-1 | Idle monthly cost of the Stage 1 Azure deployment stays within free tiers/grants, apart from items listed in the Stage 1 plan's cost table (ADR 0007). |
| NFR-COST-2 | All compute scales to zero when idle. The app holds no open connections to Azure SQL when idle. |
| NFR-COST-3 | Every SKU in Terraform is a variable defaulting to the cheapest sufficient value. |

## Accessibility and UX

| ID | Requirement |
|---|---|
| NFR-UX-1 | WCAG 2.1 AA for the panel: keyboard reachable controls, visible focus (`outline` in the accent colour), contrast ≥ 4.5:1 for text. |
| NFR-UX-2 | State is never conveyed by colour alone: status badges carry text; selected rows and navigation use `aria-selected` / `aria-current`; progress has an accessible value. (F19) |
| NFR-UX-3 | Toasts are announced through `aria-live`, use an icon matching their kind and auto-hide, except those with an action (Undo) which stay for about 8 s. (F20) |
| NFR-UX-4 | Responsive from 360 px wide to desktop (requirement MOB-1). |
| NFR-UX-5 | Document text is marked with its language (`lang="pl"` for Polish) so screen readers read it correctly. (F22) |

## Operability

| ID | Requirement |
|---|---|
| NFR-OPS-1 | Structured logs with a correlation ID that follows a document from upload through processing. |
| NFR-OPS-2 | Application Insights receives API and worker telemetry from Stage 1 (sampling on, to stay in the free ingestion allowance), through the Microsoft OpenTelemetry Distro (ADR 0014). Custom metrics and KQL dashboards come in Stage 5. |
| NFR-OPS-3 | Health probes for the API (liveness/readiness) and worker (readiness), with no dependency details exposed publicly. |
| NFR-OPS-4 | The whole stack runs locally with `docker compose up` plus the documented commands; Azure is never required to develop. |
| NFR-OPS-5 | Infrastructure is reproducible from Terraform; an Azure environment can be created and torn down with documented commands (runbook in `docs/deploy/`). |

## Maintainability

| ID | Requirement |
|---|---|
| NFR-MNT-1 | Layer rules (ADR 0002) are enforced by architecture tests in CI. |
| NFR-MNT-2 | Behaviour changes come with tests: unit tests for domain/application logic, integration tests against Docker Compose services. |
| NFR-MNT-3 | CI builds, tests and lints backend and frontend on every pull request; `main` is protected and changes arrive by pull request. |
