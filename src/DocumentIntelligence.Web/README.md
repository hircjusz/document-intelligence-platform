# DocumentIntelligence.Web

The platform's admin panel (Stage 1 task 10): sign in, upload documents, follow their processing status, read the extracted text, search, and manage categories. React + TypeScript + Tailwind CSS, built with Vite, hosted on Azure Static Web Apps (Free plan, ADR 0005). It is an ordinary client of the public API: no private endpoints.

Visual reference: the accepted panel mockup (paper look, one ink-green accent, IBM Plex Sans and Mono, stamp-style statuses); design tokens are in `src/index.css`.

## Run it

Requires Node.js 22 (`.nvmrc`). From this folder:

```bash
npm ci
cp .env.example .env.local        # then adjust; see Configuration
npm run dev                       # http://localhost:5173 (the origin the API allows in Development)
```

Against the API from `dotnet run --project src/DocumentIntelligence.Api` (port 5000, Development scheme) use `VITE_API_BASE_URL=http://localhost:5000`; against the Compose `app` profile (port 8080) use `http://localhost:8080`.

| Command                                                     | What it does                                                                      |
| ----------------------------------------------------------- | --------------------------------------------------------------------------------- |
| `npm run dev`                                               | Dev server with hot reload                                                        |
| `npm run build` / `npm run preview`                         | Production build in `dist/` / serve it on port 5173                               |
| `npm run lint`, `npm run typecheck`, `npm run format:check` | ESLint, TypeScript, Prettier (CI runs all three)                                  |
| `npm test`                                                  | Unit and component tests (Vitest, jsdom)                                          |
| `npm run e2e`                                               | Playwright end-to-end test against the running stack (below)                      |
| `npm run api:fetch` / `npm run api:generate`                | Refresh `openapi/v1.json` from the running API / regenerate `src/api/schema.d.ts` |

## Configuration

Vite bakes `VITE_*` variables into the build. None of them is a secret.

| Variable               | Meaning                                                                                                                                |
| ---------------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| `VITE_API_BASE_URL`    | Base URL of the API, e.g. `https://<api>.azurecontainerapps.io`. Empty = same origin.                                                  |
| `VITE_AUTH_MODE`       | `entra` (Microsoft sign-in) or `development`. Unset: `entra` when `VITE_ENTRA_CLIENT_ID` is set; `development` only in the dev server. |
| `VITE_ENTRA_CLIENT_ID` | Client ID of the `docintel-panel` app registration (`spa_client_id` output).                                                           |
| `VITE_ENTRA_AUTHORITY` | Default `https://login.microsoftonline.com/common` (work/school and personal accounts).                                                |
| `VITE_ENTRA_API_SCOPE` | `api://<api client id>/Documents.ReadWrite` (`api_scope` output).                                                                      |

- **Entra mode**: MSAL (`@azure/msal-browser`, auth code flow with PKCE), redirect sign-in, tokens in `sessionStorage`, an access token for the API scope on every call. App registrations and redirect URIs: [docs/deploy/entra-id.md](../../docs/deploy/entra-id.md). A production build without the Entra settings shows a configuration error instead of starting.
- **Development mode**: for the API's Development scheme (ADR 0015), which signs every request in as `local-developer`. The sign-in screen shows "Continue as local developer"; no token is sent. Never deploy a build made in this mode.
- A signed-in user who is not on the API's allowlist gets the "Sign-in failed" state with their user ID, which the owner adds to `Access:AllowedUsers`.

## How it is built

- `src/api/`: typed client generated from the API's OpenAPI document (`openapi-typescript` types + `openapi-fetch`), React Query hooks with polling while documents are Queued or Processing. CI fails when `openapi/v1.json` or `schema.d.ts` no longer match what the API serves; after an API change run the API in Development, then `npm run api:fetch && npm run api:generate`.
- `src/auth/`: the two sign-in strategies behind one `Auth` interface.
- `src/pages/`: sign-in, documents (list and details), search, ask, categories. `src/components/`: shell (sidebar, phone top bar below 760 px, search bar, page-wide drop target), `questions/` (question form, answer with sources), upload dialog, toasts, status stamps.
- URLs carry the state: `/documents/{id}?status=&category=&sort=&dir=&page=&hl=`, `/search?q=&category=`, `/ask?q=`, `/categories`. Static Web Apps rewrites every route to `index.html` (`public/staticwebapp.config.json`).

## End-to-end test

`e2e/panel.spec.ts` signs in (development mode), uploads a PDF, waits for Completed, searches for a word from it and opens the hit. It runs in CI in `.github/workflows/local-stack.yml` against the Compose `app` profile. Locally:

```bash
docker compose --profile app up -d --build            # from the repository root
VITE_AUTH_MODE=development VITE_API_BASE_URL=http://localhost:8080 npm run build
npx playwright install chromium                       # once
npm run e2e
```
