# 0001. Standalone platform behind a public API

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The work started from a CRM that needs to read documents. Document processing (OCR, classification, extraction, search) is useful well beyond that CRM: accounting needs invoices, HR needs contracts, legal needs court filings. If the processing is built as a CRM module, every other consumer has to go through the CRM or duplicate the work, and the CRM's release cycle and data model leak into the processing code.

OCR engines and AI models will change over time (Tesseract today, Azure Document Intelligence or an LLM tomorrow). Clients must not break when that happens.

## Decision

Document Intelligence is a **standalone product** with its own repository, deployment and data store.

- Every client, including the platform's own web panel, uses only the **public REST API**. There are no private endpoints for the panel.
- In Stage 1 the only client is the web panel. The CRM is a **future** client; its integration is not part of Stage 1.
- API responses never expose which OCR engine or AI model produced a result. Engine-specific failures are mapped to engine-neutral reasons.
- The API is a public contract: breaking changes go to a new version (`/api/v2/...`); additive changes stay in the current version.

## Alternatives considered

| Option | Why not |
|---|---|
| Module inside the CRM | Couples release cycles and data models; other clients would depend on the CRM. |
| Shared library used by each client | Every client would run its own OCR and storage; no central search, no single place to change engines. |
| Expose engine output directly (for example the Document Intelligence JSON) | Clients would break when the engine changes. |

## Consequences

- The panel is built exactly like an external client would be, which keeps the API honest and complete.
- The API needs versioning, an engine-neutral error model and, later, a webhook for completion notifications.
- Authentication must serve both interactive users (panel) and service clients (CRM, client credentials); see ADR 0006.
