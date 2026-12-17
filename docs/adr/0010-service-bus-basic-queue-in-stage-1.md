# 0010. Service Bus Basic as the product's message broker (queues only)

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The OCR worker runs on Azure Container Apps from Stage 1 (ADR 0004) and scales on queue length with a KEDA rule, so a real queue is needed in Azure from Stage 1. CLAUDE.md originally placed Service Bus in Azure at Stage 2, with the emulator used locally for the MVP.

Service Bus tiers (Microsoft Learn, December 2026):

- **Basic**: queues only, billed per operation, no fixed monthly charge (about USD 0.05 per million operations; cents a month at this project's volumes). Queues have dead-letter subqueues.
- **Standard**: adds topics and subscriptions, sessions, transactions and duplicate detection, with a fixed monthly base charge (about USD 10) that includes a block of operations.

Prices are indicative; check the Azure pricing calculator before provisioning.

The owner chose to stay on Basic, also after Stage 1, rather than pay the Standard base charge for a learning project.

## Decision

- The product uses an Azure Service Bus namespace on the **Basic** tier, from Stage 1 onward. The SKU is a Terraform variable with `Basic` as the default (ADR 0007).
- Stage 1 has one queue, `document-processing`, between the API and the OCR worker. The same SDK and message contract run against the local emulator and Azure.
- The product design does **not** rely on Standard-only features:
  - **Fan-out without topics.** Each consumer gets its own queue (for example `ocr-requests`, `analysis-requests`, `indexing-requests`). The producer sends to the queues it needs, through the transactional outbox, or Event Grid delivers one event to several Service Bus queues (Event Grid supports Service Bus queues as event handlers).
  - **No duplicate detection.** Handlers are idempotent and deduplicate by message ID in the database (already a project rule: at-least-once delivery).
  - **No Service Bus transactions or sessions.** Atomicity between the database and the queue comes from the outbox; ordering, where needed, is enforced by document state, not by sessions.
- **Topics, subscriptions, filters, sessions and duplicate detection are practised in a time-boxed lab** on a separate Standard namespace, created for the exercise and deleted the same day (Standard is billed for the hours it exists). Notes go in `docs/ai-200/`.

## Alternatives considered

| Option | Why not |
|---|---|
| Standard from Stage 2 for the product | Fixed monthly charge for features the product can do without. |
| Azure Storage Queue | Different adapter from the local Service Bus emulator; fewer features (no built-in dead-letter queue); weaker AI-200 fit. |
| Deploy only the API and panel in Stage 1, keep OCR local | The Stage 1 goal would only be proven locally; KEDA practice postponed. |

## Consequences

- The Service Bus bill stays at cents a month for the whole project.
- Adding a new consumer means adding a queue and updating the producer or the Event Grid subscription, instead of adding a subscription to a topic.
- The Stage 2 goal ("processing survives failures and heavy load") is met with dead-letter queues, retries, the outbox and idempotent handlers, all available on Basic.
- If a real requirement appears that needs Standard (for example many independent consumers with filters, or ordered sessions), a new ADR supersedes this one.
