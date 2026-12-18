# 0014. Microsoft OpenTelemetry Distro for Application Insights, and health probes

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

Stage 1 task 8 needs telemetry from the API and the OCR worker in Application Insights with sampling, off by default locally (NFR-OPS-2), a document correlation ID from upload through processing (NFR-OPS-1), and health probes for Container Apps that expose no dependency details (NFR-OPS-3).

Options checked on Microsoft Learn (December 2026):

| Option | Findings |
|---|---|
| Application Insights SDK 2.x (`Microsoft.ApplicationInsights.AspNetCore` / `.WorkerService`) | Classic API; Microsoft points new apps away from it. |
| Application Insights SDK 3.x | Built on OpenTelemetry; meant for upgrading 2.x apps with little change. |
| Azure Monitor OpenTelemetry Distro (`Azure.Monitor.OpenTelemetry.AspNetCore`) | Still supported, but no longer the recommendation for new .NET apps. |
| Microsoft OpenTelemetry Distro (`Microsoft.OpenTelemetry`) | The current recommendation for new .NET apps. One `UseMicrosoftOpenTelemetry()` call: ASP.NET Core, HttpClient, SqlClient and Azure SDK instrumentation, logs, metrics, Live Metrics; exports to Azure Monitor, OTLP or both. Rate-limited sampling at 5 traces per second by default (`TracesPerSecond`, or `SamplingRatio` for a fixed percentage); logs follow the trace sampling decision. Entra ID authentication through `AzureMonitor.Credential`. |

Container Apps probes are HTTP or TCP only (no exec), and the worker had no HTTP listener.

## Decision

- Both hosts call `AddServiceDefaults(serviceName)` from a small shared project, `DocumentIntelligence.ServiceDefaults`, which references no other project. It wires the Microsoft OpenTelemetry Distro and maps the health endpoints.
- **Off unless configured.** Nothing is exported without a destination: `APPLICATIONINSIGHTS_CONNECTION_STRING` (or `AzureMonitor:ConnectionString`) turns on Application Insights, `OTEL_EXPORTER_OTLP_ENDPOINT` turns on OTLP (for example a local Aspire dashboard). Local runs and tests export nothing.
- **Managed identity (ADR 0012).** With `AzureMonitor:ManagedIdentityClientId` the exporter authenticates with the app's user-assigned identity (role *Monitoring Metrics Publisher* on the Application Insights resource), so local authentication can be disabled on the resource. The connection string identifies the resource and endpoint; it is configuration, not a credential, once local auth is off.
- **Sampling** stays at the distro's default of 5 traces per second per replica, well inside the free ingestion allowance at Stage 1 volumes; `AzureMonitor:TracesPerSecond` or `AzureMonitor:SamplingRatio` change it. Health probe requests are not traced.
- **Correlation.** The document ID is the correlation ID: the API puts it on the request span (`docintel.document.id`) and in the log scope (`DocumentId`) for upload and every `/api/documents/{id}` call; the outbox sends it as the message's `CorrelationId` inside a `Send ProcessDocument` span, so the Service Bus SDK carries that trace to the worker; the worker's `ProcessDocument` span and log scope carry it too. Log scopes are exported, so `customDimensions.DocumentId` finds one document's logs from both apps. The upload request and the later outbox send are separate traces (the outbox row does not store the request's trace context); the document ID joins them.
- **Probes.** `GET /health/live` runs no checks (liveness); `GET /health/ready` runs every registered check: database (`CanConnect`), Blob container (exists, or answers when it is created on first use), and in the worker the queue consumer (receiving). Answers are only `Healthy`, `Degraded` or `Unhealthy` (503); the failing check and its error go to the logs. Each check times out after 5 seconds. Both endpoints are anonymous and stay so when authentication arrives (task 9). The Service Bus queue is not probed from the API: its identity can only send, and the outbox keeps messages while the queue is down.
- **Worker as a minimal web host.** The worker uses `WebApplication` only to serve the two probes: port from `ASPNETCORE_HTTP_PORTS` (8080 in the container image), `http://localhost:5081` when nothing is configured, so it does not collide with the API locally. It has no ingress.

## Consequences

- One telemetry setup for every host; future workers get it by calling `AddServiceDefaults`.
- NFR-OPS-2 is met with OpenTelemetry from Stage 1; Stage 5 adds custom metrics, KQL queries and workbooks on top rather than replacing the SDK.
- The distro sends its own usage statistics (SDK stats) to Microsoft when it is on; `APPLICATIONINSIGHTS_SDKSTATS_DISABLED=true` and `APPLICATIONINSIGHTS_STATSBEAT_DISABLED=true` (process environment variables, not configuration keys) turn that off.
- Readiness opens a database connection on every probe while a replica runs. Replicas scale to zero, so this does not keep the free-tier database awake when the platform is idle; probe periods and failure thresholds in Terraform (task 13) must allow for the database resuming from auto-pause.
- `DocumentIntelligence.ServiceDefaults` is a new project with its own rule in the architecture tests.
