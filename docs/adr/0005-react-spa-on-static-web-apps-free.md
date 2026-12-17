# 0005. React + TypeScript + Tailwind admin panel on Azure Static Web Apps (Free)

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

Stage 1 needs a simple admin panel: sign in, upload documents, see processing status and extracted text, search, manage categories. The accepted mockup (see `docs/requirements/stage-1-mvp.md`) defines the screens. The panel is "just another API client" (ADR 0001). Hosting should be free.

## Decision

- **React + TypeScript + Tailwind CSS**, built with **Vite**, in `src/DocumentIntelligence.Web/`.
- Hosted on **Azure Static Web Apps, Free plan**, as static files only.
- The SPA calls the Container Apps API directly over HTTPS with a bearer token (ADR 0006). The SWA "linked backend" and built-in auth are **not** used.
- Visual direction comes from the accepted mockup: paper-like background, one ink-green accent, IBM Plex Sans and IBM Plex Mono, stamp-style status badges.

## Alternatives considered

| Option | Why not |
|---|---|
| Blazor WebAssembly | Keeps one language, but the owner chose React; larger download; fewer UI libraries. |
| Server-rendered UI inside the API (Razor Pages) | Would give the panel privileged access to internals and blur the "public API only" rule. |
| SWA Standard with linked Container App backend | Standard plan costs money; linking is not needed when the SPA sends tokens directly. |
| Hosting the SPA in a container app | Pays for compute to serve static files. |

## Consequences

- CORS must be configured on the API for the SWA origin (and `http://localhost:5173` in development).
- The SPA owns its routing; SWA needs a navigation fallback (`staticwebapp.config.json`) so deep links work.
- Frontend tests (unit with Vitest, component tests) join CI.
