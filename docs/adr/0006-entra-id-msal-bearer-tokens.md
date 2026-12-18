# 0006. Sign-in with Microsoft Entra ID (MSAL), bearer tokens straight to the API

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

Users sign in to the panel; later, service clients (CRM) call the API without a user. Static Web Apps has built-in auth, but forwarding identity to a Container Apps backend through SWA requires linking the backend, which needs the paid Standard plan (ADR 0005). The accepted login screen says sign-in works with work or school accounts and with personal Microsoft accounts.

## Decision

- Two Entra ID app registrations (free):
  - **API**: exposes a scope (for example `api://<api-app-id>/Documents.ReadWrite`) and, for service clients later, application roles.
  - **SPA**: public client, redirect URIs for the SWA host and localhost, requests the API scope.
- The SPA uses **MSAL (`@azure/msal-browser`, `@azure/msal-react`)** with authorization code flow + PKCE, acquires an access token for the API scope and sends it as `Authorization: Bearer`.
- The API validates JWTs with `Microsoft.Identity.Web` (issuer, audience, signature, scope) and allows the SPA origin via CORS.
- Supported account types: **work/school accounts and personal Microsoft accounts**, as the accepted login screen promises.
- Access to the workspace in Stage 1 is controlled by an **allowlist** of user object IDs in API configuration; a signed-in user not on it gets `403` and the panel shows the "no access to this workspace yet" state from the mockup. Roles and multi-workspace tenancy are later work.
- Service clients (CRM, later) use the **client credentials** flow with an app role; same API, same token validation.

## Alternatives considered

| Option | Why not |
|---|---|
| SWA built-in auth + linked backend | Requires SWA Standard. |
| SWA built-in auth, API trusts a forwarded header | Insecure without the linked-backend trust boundary. |
| Own username/password store | Security burden, no benefit; Entra ID is free. |
| Work/school accounts only | Contradicts the accepted login screen; excludes individual users named in PRODUCT.md. |
| Azure AD B2C | No longer sold to new customers since 1 May 2025. |
| Microsoft Entra External ID (external tenant) | B2C's successor: self-service sign-up with email or social accounts, app roles instead of an allowlist, core offer free up to 50,000 monthly active users. Not needed while the panel serves the owner and a few invited users; adds a second tenant, and client credentials (future CRM) in an external tenant need a paid M2M add-on. Revisit when the panel opens to self-registering customers; MSAL and `Microsoft.Identity.Web` stay, only authority and registrations change. |

## Consequences

- Personal accounts require the `common` (or `consumers` + `organizations`) authority and token version 2; app roles assigned in a tenant do not apply to personal accounts, which is why Stage 1 uses an allowlist.
- "Create a free account" on the login screen links to Microsoft account sign-up; the platform itself does not create accounts in Stage 1.
- Outbound access from the API and workers to Azure resources uses managed identities from Stage 1 (ADR 0012); this is independent of client auth, and the API app registration is used only to validate inbound tokens.
