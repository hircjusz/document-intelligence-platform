# 0010. Service Bus Basic queue in Azure from Stage 1

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The OCR worker runs on Azure Container Apps from Stage 1 (ADR 0004) and scales on queue length with a KEDA rule. CLAUDE.md originally placed Service Bus in Azure at Stage 2, with the Service Bus emulator used locally for the MVP. A worker deployed to Azure in Stage 1 still needs a real queue there.

## Decision

- Provision an Azure Service Bus namespace on the **Basic** tier in Stage 1, with one queue (`document-processing`) between the API and the OCR worker.
- The same Service Bus SDK and message contract are used against the local emulator and against Azure.
- The worker's KEDA scale rule reads the Service Bus queue length.
- Topics and subscriptions (which need Standard), dead-letter tooling, Event Grid and the rest of the event-driven work stay in Stage 2. Moving to Standard then is a SKU variable change in Terraform.

## Alternatives considered

| Option | Why not |
|---|---|
| Azure Storage Queue in Stage 1 | No new service, but a different adapter from the local emulator, and it would be replaced in Stage 2. |
| Deploy only the API and panel to Azure in Stage 1, keep OCR local | The Stage 1 goal would only be proven locally; KEDA practice would be postponed. |
| Service Bus Standard from Stage 1 | Base monthly charge for topics that Stage 1 does not use. |

## Consequences

- Cost: Basic is billed per operation, so it costs only a few cents a month at Stage 1 volumes (check the pricing page before provisioning).
- Basic has queues only; anything that needs topics waits for Stage 2 and Standard.
- The SKU is a Terraform variable with `Basic` as the default (ADR 0007).
