# 0015. API authentication: Entra ID in Azure, a Development scheme locally, allowlist in configuration

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

ADR 0006 chose Entra ID bearer tokens validated by `Microsoft.Identity.Web` and a Stage 1 allowlist of user object IDs. Stage 1 task 9 has to decide how that looks in code and configuration:

- Local development, the Compose `app` profile, the smoke scripts and the existing integration tests must keep working without an Entra ID tenant or tokens.
- A deployment that forgets its auth settings must never end up serving documents anonymously.
- The owner confirmed (requirements Q2) that the allowlist is managed in configuration only, not in the panel.
- Personal Microsoft accounts sign in through the `common` authority, so a user's `oid` in the token is not the object ID shown for them in the owner's directory. The owner needs a reliable way to find the ID to allowlist.
- Creating app registrations needs directory rights (Application Developer or more); the GitHub Actions deployment identity (ADR 0011) has Azure RBAC on a resource group only.

## Decision

- **Two schemes, one policy.** `Authentication:Scheme` is `Entra` (JWT bearer via `Microsoft.Identity.Web`, section `AzureAd`) or `Development` (every request is signed in as `Authentication:Development:UserId` with the API scope). When unset: Entra if `AzureAd:ClientId` is set, Development in the `Development` environment, otherwise **the API refuses to start**. The Development scheme is refused outside the `Development` environment. Both schemes go through the same fallback authorization policy: authenticated, `scp` contains `Documents.ReadWrite`, object ID in `Access:AllowedUsers` (the development user is allowed implicitly).
- **Fallback policy, explicit opt-outs.** Every endpoint requires the policy unless it calls `AllowAnonymous()`: the health probes always, the OpenAPI document only in Development (the panel generates its client from it).
- **401 vs 403.** Missing, expired, foreign-audience, foreign-issuer or wrongly signed tokens get `401` (JWT handler). A valid token without the scope gets `403`. A valid token of a user who is not allowlisted gets `403` with a problem body titled "No access to this workspace" that carries the caller's own `userId`, and the API logs it; the owner copies that ID into `Access:AllowedUsers`.
- **CORS** allows only `Cors:AllowedOrigins` (the Static Web Apps host in Azure; `http://localhost:5173` in `appsettings.Development.json`), the methods the API uses, the headers `Authorization`, `Content-Type` and `Idempotency-Key`, and exposes `Location` and `Content-Disposition` (download file names, ADR 0016). CORS runs before authentication so preflights need no token.
- **App registrations as code in a separate Terraform root** (`infrastructure/terraform/entra-id`, `azuread` provider), applied once by the owner with their own sign-in; local state, no secrets in it (both apps have no credentials). The main Azure root (task 13) takes the resulting client IDs as variables.
- **Integration tests issue tokens locally**: the test host trusts a generated RSA key and a fixed issuer instead of the Entra ID metadata; audience, lifetime, scope and allowlist are validated as in Azure.

## Alternatives considered

| Option | Why not |
|---|---|
| No authentication when Entra is not configured | A deployment with a missing setting would silently serve documents to anyone. |
| Local tokens from a fake identity provider container for development | More moving parts for every developer and for the smoke scripts; the Development scheme gives the same code path through the authorization policy. Tests still cover real JWT validation with locally issued tokens. |
| Allowlist in the database, managed in the panel | Owner's decision (Q2): configuration only in Stage 1. |
| App registrations in the main Terraform root, applied by GitHub Actions | The deployment identity would need Microsoft Graph application permissions (`Application.ReadWrite.OwnedBy` or more), a tenant-wide right out of proportion to two registrations that rarely change. |
| App roles for access instead of an allowlist | App role assignments do not apply to personal Microsoft accounts (ADR 0006). |

## Consequences

- A container app without `AzureAd__ClientId` fails at startup with a message naming the key, so the deployment notices.
- The Compose `app` profile runs the API container in the `Development` environment to use the Development scheme; never set that environment in Azure.
- Service clients (client credentials, app roles, no `scp`) are refused until a later stage adds an app-role branch to the policy.
- Adding a user is a configuration change (`Access__AllowedUsers__N` on the container app) and a new revision.
