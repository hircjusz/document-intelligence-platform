# 0004. Host the API and workers on Azure Container Apps from Stage 1

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The API needs HTTP ingress; the OCR worker needs to run only while there is work and scale with queue length. Both should cost nothing when idle. Container Apps is also a core AI-200 skill (environments, revisions, KEDA scaling).

The Container Apps Consumption plan bills per second of vCPU and memory, scales to zero, and includes a monthly free grant per subscription (180,000 vCPU-seconds, 360,000 GiB-seconds and 2 million requests).

## Decision

- **Azure Container Apps on the Consumption profile from Stage 1**, one Container Apps environment.
- Two container apps in Stage 1:
  - `api`: external HTTP ingress, min replicas 0, HTTP scale rule.
  - `worker-ocr`: no ingress, min replicas 0, KEDA scale rule on queue length.
- Each app has its own Dockerfile in `infrastructure/docker/`.
- Configuration through environment variables and Container Apps secrets in Stages 1–4; Managed Identity and Key Vault replace secrets in Stage 5.

## Alternatives considered

| Option | Why not |
|---|---|
| Azure App Service | No scale to zero on cheap plans; always-on cost. Practised only as an AI-200 lab. |
| Azure Functions for the worker | OCR with Tesseract needs native libraries and long CPU runs; a container is simpler. Functions come in Stage 2 for event glue. |
| AKS | Cluster cost and operational overhead; lab only in Stage 4. |
| Azure Container Instances | No built-in queue-based autoscaling or revisions. |

## Consequences

- Idle cost is zero; first request after idle has a cold start of a few seconds. Acceptable for an admin panel; the panel shows a loading state.
- The worker's scale rule needs a queue that KEDA can read in Azure. CLAUDE.md places Service Bus in Azure at Stage 2 (emulator locally for the MVP); deploying the worker in Stage 1 forces an earlier choice. Recommended: a Service Bus **Basic** namespace (queues only, billed per operation, effectively cents a month). This is an open question in the Stage 1 plan, to be confirmed by the owner and recorded in its own ADR.
- Upload of files up to 50 MB goes through the API; the request body limit must be raised from the Kestrel default (about 30 MB) and the API must stream to Blob rather than buffer.
