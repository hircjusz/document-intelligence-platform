# AI-200 learning backlog

Exam: **AI-200, Developing AI Cloud Solutions on Azure** ([study guide](https://learn.microsoft.com/credentials/certifications/resources/study-guides/ai-200)). Skill areas as listed on the study guide when this file was written (December 2026); check the guide for changes before planning a study block.

Rule: a skill is practised through a product feature of this platform when one needs it. Skills the product does not need are practised in a **lab**: a short, separate exercise, created and torn down, with notes here. Python is learned separately and stays out of this repo.

Status: `todo`, `doing`, `done`.

## 1. Develop containerized solutions on Azure

| Skill | How it is practised | Stage | Status |
|---|---|---|---|
| Build, store, version and manage images in Azure Container Registry | Lab: temporary ACR Basic, deleted afterwards; the product stays on GHCR (ADR 0009) | 4 (lab) | todo |
| Build and run images with ACR Tasks | Same lab: build the API and worker images with ACR Tasks, pull with Managed Identity | 4 (lab) | todo |
| Deploy containers to App Service (env vars and secrets) | Lab: run the API image on App Service | 4 (lab) | todo |
| Deploy to Azure Container Apps, environment configuration, revisions | API and OCR worker hosting (ADR 0004); revisions and traffic splitting in Stage 4 | 1, 4 | todo |
| Event-driven scaling with KEDA in Container Apps | Worker scales on queue length | 1, 4 | todo |
| Deploy and manage apps on AKS with manifest files | Lab: same images on AKS (`infrastructure/kubernetes/`) | 4 (lab) | todo |
| Monitor and troubleshoot AKS and Container Apps (logs, events, connectivity) | Container Apps log streams and system logs during Stage 1 deployment; AKS lab | 1, 4 | todo |

## 2. Develop AI solutions by using Azure data management services

| Skill | How it is practised | Stage | Status |
|---|---|---|---|
| Cosmos DB for NoSQL: SDK, queries | Chat history (ADR 0020): point reads, a query in one partition, patch, TTL; later the processing timeline / audit store | 3 | doing |
| Cosmos DB: indexing policies, consistency, RU optimisation | Chat container: turns left out of the index, session consistency, throughput capped at the free tier; later the timeline container | 3 | doing |
| Cosmos DB: embeddings and vector similarity search | Lab or comparison against Azure SQL vector | 3 | todo |
| Cosmos DB: change feed processor | Indexing worker consumes the timeline change feed | 3 | todo |
| Azure Database for PostgreSQL (SDK, schema, indexing, pgvector, RAG, connection optimisation) | **Lab only.** The product uses Azure SQL (ADR 0003); the same RAG feature is rebuilt in a throwaway PostgreSQL + pgvector lab to cover the exam. Concepts map to Azure SQL `vector` work in Stage 3. | 3 (lab) | todo |
| Azure Managed Redis: caching, expiration, invalidation | Cache hot search results | 3 | todo |
| Azure Managed Redis: vector indexing | Lab: vector index experiment | 3 (lab) | todo |

## 3. Connect to and consume Azure services

| Skill | How it is practised | Stage | Status |
|---|---|---|---|
| Service Bus: queues, messages | API → OCR worker queue (emulator locally): outbox sender in the API, peek-lock `ServiceBusProcessor` in the worker | 1 | doing |
| Service Bus: dead-letter queue, retries | OCR worker in Stage 1: back-off, abandon, dead-letter after the last attempt; event-driven pipeline on Basic queues (ADR 0010) in Stage 2 | 1, 2 | doing |
| Service Bus: topics, subscriptions, filters, sessions, duplicate detection | Lab on a temporary Standard namespace, deleted the same day (ADR 0010) | 2 (lab) | todo |
| Event Grid: filters, custom events, retries | Blob events and processing milestones | 2 | todo |
| Azure Functions: triggers and bindings, serverless APIs | Webhook delivery, DLQ alerts | 2 | todo |
| Azure Functions: configure and deploy function apps | Flex Consumption deployment via Terraform and Actions | 2 | todo |

## 4. Secure, monitor and troubleshoot Azure solutions

| Skill | How it is practised | Stage | Status |
|---|---|---|---|
| Managed identities and RBAC for Azure resource access | API and OCR worker reach Blob, Service Bus and Azure SQL with user-assigned identities; KEDA scale rule with managed identity (ADR 0012) | 1 | todo |
| Key Vault: secrets, rotation, retrieval | Replace the remaining Container Apps secret (GHCR pull token) | 5 | todo |
| App Configuration | Feature flags, OCR engine selection | 5 | todo |
| OpenTelemetry SDKs, distributed tracing | Trace upload → queue → worker → search. Stage 1: Microsoft OpenTelemetry Distro in API and worker, document ID on spans and log scopes (ADR 0014) | 5 (basic App Insights in 1) | doing |
| KQL for logs and metrics | Saved queries and workbook for processing latency and failures | 5 | todo |

## Also used (supporting, not exam headings)

- Blob Storage SDK (Stage 1), Microsoft Entra ID app registrations and MSAL (Stage 1), Azure Document Intelligence SDK (Stage 1, task 15), Terraform and GitHub Actions (all stages).

## Notes

Notes from each exercise go in this folder, one file per topic (for example `keda-service-bus-scaling.md`), linked from the table above when written.
