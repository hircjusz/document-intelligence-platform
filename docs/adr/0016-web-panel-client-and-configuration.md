# 0016. Web panel: generated API client, build-time configuration and a development sign-in mode

- **Status:** Accepted
- **Date:** 2026-12-21

## Context

Stage 1 task 10 builds the React panel (ADR 0005) against the public API. It has to call every endpoint with matching types, sign in with Entra ID through MSAL (ADR 0006), and also work against the local stack, where the API runs the Development authentication scheme and no tenant exists (ADR 0015). The Stage 1 "done when" asks for an automated browser test of the whole flow.

## Decision

- **Generated, typed client.** The API's OpenAPI document is committed as `src/DocumentIntelligence.Web/openapi/v1.json`; `openapi-typescript` turns it into types and `openapi-fetch` makes the calls. CI starts the API in Development, fetches the document and fails when the committed copy or the generated types differ, so a contract change cannot reach the panel unnoticed. To make the document exact the API serializes numbers strictly (no numbers as strings) and declares the result types of every endpoint.
- **Server state in TanStack Query**, with polling every 3 s only while a shown document is Queued or Processing (DOC-6 allows polling in Stage 1). **Routing with React Router**; filters, sorting, the open document, the search query and the phrase to highlight live in the URL.
- **Build-time configuration** (`VITE_*`): API base URL, auth mode and the Entra settings. Static Web Apps serves one build per environment, built by the pipeline with that environment's values; none of them is a secret.
- **Two sign-in strategies behind one interface.** `entra`: MSAL redirect flow with PKCE, tokens in `sessionStorage`, an access token for `Documents.ReadWrite` on every request. `development`: a "Continue as local developer" button and no token, for the API's Development scheme; used by default only in the Vite dev server, and a production build without Entra settings refuses to start.
- **End-to-end test with Playwright** against the Compose `app` profile in the existing local-stack workflow, using the development mode; unit and component tests with Vitest and Testing Library run in the main CI workflow.

## Alternatives considered

| Option | Why not |
|---|---|
| Hand-written fetch calls and types | Drift from the API goes unnoticed until runtime. |
| Runtime configuration (`/config.json` fetched at start) | One build for all environments, but an extra request before sign-in and one more file to deploy; Stage 1 has one Azure environment. Can be added later without changing the code that reads the settings. |
| Static Web Apps built-in authentication | Needs a linked backend (Standard plan) to pass identity to the API; ADR 0006 already chose bearer tokens straight to the API. |
| `@azure/msal-react` | Its templates and hooks add little over a small wrapper, and the wrapper lets the development mode share the same interface. |
| A fake identity provider for the end-to-end test | The Development scheme already exercises the API's authorization policy; real token validation is covered by the API's integration tests. |

## Consequences

- Changing an endpoint's contract means regenerating the client in the same pull request (`npm run api:fetch && npm run api:generate`).
- The Static Web Apps deployment (task 13) must build the panel with `VITE_API_BASE_URL`, `VITE_ENTRA_CLIENT_ID` and `VITE_ENTRA_API_SCOPE`, and the API's `Cors__AllowedOrigins` must hold the Static Web Apps origin.
- The API exposes `Content-Disposition` through CORS so downloads keep their file names.
