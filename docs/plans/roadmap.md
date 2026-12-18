# Roadmap: stages 1–5

Every stage ends with working functionality. Infrastructure is added when a product feature needs it (ADR 0007). The AI-200 skills practised in each stage are tracked in [`docs/ai-200/learning-backlog.md`](../ai-200/learning-backlog.md).

## Stage 1: Document Processing MVP (current)

**Done when:** a signed-in user uploads a PDF in the panel and can search for any phrase in its content.

- React panel on Static Web Apps (Free) with Entra ID sign-in: documents list, upload dialog, details, search, categories, phone layout.
- .NET 10 API and OCR worker on Azure Container Apps (Consumption, scale to zero).
- Blob Storage for originals; Azure SQL Database (free offer) for metadata, per-page text and full-text search.
- Queue between API and worker: Service Bus emulator locally, Service Bus Basic in Azure (ADR 0010).
- **Managed identities** (one user-assigned identity per container app) with RBAC roles for Blob, Service Bus and Azure SQL (Entra authentication only); no connection strings or keys for Azure resources (ADR 0012).
- Tesseract OCR by default, Azure Document Intelligence (F0) as a second engine behind the same port.
- Keyword-based automatic categorisation from user-defined categories.
- Application Insights basic telemetry.

Detailed tasks: [stage-1-mvp.md](stage-1-mvp.md). Requirements: [`docs/requirements/stage-1-mvp.md`](../requirements/stage-1-mvp.md).

## Stage 2: Event-driven architecture

**Done when:** processing survives failures and heavy load.

- Service Bus stays on **Basic** (ADR 0010): one queue per consumer instead of topics, fan-out by the outbox or by Event Grid delivering to several queues; dead-letter queue handling and a replay tool in the panel or CLI.
- **Topics, subscriptions, filters, sessions and duplicate detection** in a time-boxed lab on a temporary Standard namespace, deleted the same day.
- **Event Grid**: Blob `BlobCreated` events, custom events for processing milestones; filters and retry policies.
- **Azure Functions** (.NET isolated, Flex Consumption) for event glue, for example webhook delivery to clients and dead-letter alerts.
- Webhook for clients when processing completes (signed payloads, retries).
- Idempotency hardening: deduplication keys, outbox, poison-message handling; load test with a few thousand documents.
- First external client contract review (CRM readiness: client credentials, rate limits).

## Stage 3: AI and RAG

**Done when:** you ask about document content and get an answer citing source pages.

- `Worker.Ai`: AI classification and field extraction (invoice number, seller, dates, amounts) replacing the keyword scorer behind the same port; extracted fields appear in the details panel (requirement DET-6).
- Embeddings per page chunk stored in **Azure SQL native `vector`**; semantic search and question answering with metadata filters (category, tags, date) and cited pages.
- **Cosmos DB for NoSQL** with **Change Feed Processor** for a concrete need, for example the processing timeline / audit stream consumed by the indexing worker.
- **Azure Managed Redis** for caching hot search results and, optionally, a vector index experiment.
- `Worker.Indexing` split out when indexing and embedding have different scaling needs from OCR.
- `GET /api/documents/{id}/analysis` implemented (summary, classification, fields).

## Stage 4: Scaling and container platform depth

**Done when:** document processing scales automatically.

- Images stay on GHCR (ADR 0009). **ACR lab**: a temporary ACR Basic registry, ACR Tasks builds and Managed Identity pulls, deleted after the exercise.
- KEDA tuning (messages per replica, cooldown, max replicas) based on measured throughput.
- Revisions and traffic splitting for safe API releases; **Container Apps jobs** for batch reprocessing and cleanup (purging soft-deleted documents).
- **AKS lab**: the same images deployed with Kubernetes manifests in `infrastructure/kubernetes/`, created and torn down for the exercise.

## Stage 5: Security and observability

**Done when:** production-grade access control and full diagnostics.

- Managed identities already cover SQL, Blob and Service Bus from Stage 1 (ADR 0012). Stage 5 narrows the deployment identity's rights and reviews role assignments.
- **Key Vault** for the remaining secrets with rotation, starting with the GHCR pull token (ADR 0009), which managed identity cannot replace; **App Configuration** for feature flags and engine selection.
- **OpenTelemetry** SDK instrumentation across API, workers and Functions; distributed traces in Application Insights.
- **Log Analytics and KQL**: saved queries and a workbook for processing latency, failure reasons and cost signals.
- Roles and workspaces (multi-tenant access) if a real client needs them.
