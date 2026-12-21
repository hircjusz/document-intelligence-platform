# Entra ID app registrations (Stage 1)

Sign-in for the panel and token validation in the API ([ADR 0006](../adr/0006-entra-id-msal-bearer-tokens.md), [ADR 0015](../adr/0015-api-authentication-modes-and-allowlist.md)). Two free app registrations in the directory of `Subscription 1` (the owner's personal account, see [README](README.md)):

| Registration | Purpose | Key settings |
|---|---|---|
| `docintel-api` | Token audience of the API | Identifier URI `api://<api client id>`, delegated scope `Documents.ReadWrite` (users can consent), access token version 2, accounts: work/school and personal Microsoft accounts |
| `docintel-panel` | The React panel (MSAL, public client, auth code + PKCE) | SPA redirect URIs, API permission `Documents.ReadWrite`, pre-authorized on the API (no consent prompt), access token version 2, same account types |

Neither has a client secret or certificate. Service clients (CRM, client credentials) come later and get their own registration and an app role.

The same Terraform root also creates the GitHub Actions deployment identity `docintel-github-deploy` (OIDC federated credential for the `dev` environment, no secret, ADR 0011) and the Entra group `docintel-sql-admins` that administers the Azure SQL server; see [stage-1-azure.md](stage-1-azure.md).

## Create them with Terraform (recommended)

Applied once by the owner from their machine. The GitHub Actions deployment identity cannot create app registrations (ADR 0015).

```bash
# 1. the right account and directory (never the Legisratios tenants)
az account show --query "{name:name, id:id, user:user.name, tenant:tenantId}" -o table
az account set --subscription 97584fee-0207-41e6-b614-a4692178600c
TENANT_ID=$(az account show --query tenantId -o tsv)

# 2. apply
cd infrastructure/terraform/entra-id
terraform init
terraform apply -var "tenant_id=$TENANT_ID"
#   add the Static Web Apps host once it exists (task 13):
#   terraform apply -var "tenant_id=$TENANT_ID" -var 'spa_redirect_uris=["http://localhost:5173/","https://<name>.azurestaticapps.net/"]'

# 3. values for the API and the panel
terraform output
```

- Commit the generated `.terraform.lock.hcl` after the first `terraform init`.
- State stays local (`terraform.tfstate`, ignored by git). It holds no secrets. Keep it with the repository checkout; if it is lost, `terraform import` the registrations or delete them in the portal and apply again (the client IDs then change).
- Display names can be changed with `-var name_prefix=...`.

## Or create them by hand (portal)

Entra ID > App registrations > New registration, in the directory of Subscription 1:

1. **API**: name `docintel-api`; supported account types "Accounts in any organizational directory and personal Microsoft accounts"; no redirect URI. Then:
   - Manifest: `"requestedAccessTokenVersion": 2` (under `api`).
   - Expose an API: set Application ID URI to `api://<client id>`; add scope `Documents.ReadWrite`, "Admins and users" can consent, with the consent texts from `main.tf`.
2. **Panel**: name `docintel-panel`; same account types; redirect URI platform **Single-page application**: `http://localhost:5173/` (and the Static Web Apps URL later). Then:
   - Manifest: `"requestedAccessTokenVersion": 2`.
   - API permissions: Add > My APIs > `docintel-api` > delegated `Documents.ReadWrite`.
3. Back in **API** > Expose an API > Add a client application: the panel's client ID, with the `Documents.ReadWrite` scope.

## Configure the API

| Setting (environment variable form) | Value |
|---|---|
| `AzureAd__ClientId` | `api_client_id` output |
| `AzureAd__TenantId` | `common` (default in `appsettings.json`; work/school and personal accounts) |
| `AzureAd__Scopes` | `Documents.ReadWrite` (default) |
| `Access__AllowedUsers__0`, `__1`, ... | user IDs allowed into the workspace (also accepted as one comma-separated `Access__AllowedUsers`) |
| `Cors__AllowedOrigins__0` | the Static Web Apps origin, `https://<name>.azurestaticapps.net` (no trailing slash) |

None of these is a secret; they are plain environment variables on the container app (task 13). The API refuses to start outside the `Development` environment when `AzureAd__ClientId` is missing.

### Finding a user's ID for the allowlist

With personal Microsoft accounts the `oid` in the token is not the object ID shown for the user in the portal. Let the user sign in to the panel: the API answers `403` with a problem titled "No access to this workspace" whose `userId` is the value to add (the API also logs it: "Signed-in user ... is not on the access allowlist"). Add it to `Access__AllowedUsers` and restart or redeploy the API.

## Configure the panel (task 10)

| MSAL setting | Value |
|---|---|
| `clientId` | `spa_client_id` output |
| `authority` | `https://login.microsoftonline.com/common` |
| scopes | `api_scope` output, `api://<api client id>/Documents.ReadWrite` |
| `redirectUri` | `http://localhost:5173/` locally, the Static Web Apps URL in Azure |

The panel takes these as build-time variables: `VITE_ENTRA_CLIENT_ID`, `VITE_ENTRA_AUTHORITY` (default `common`), `VITE_ENTRA_API_SCOPE`, plus `VITE_API_BASE_URL` for the API (see `src/DocumentIntelligence.Web/README.md`). The redirect URI is the page's own origin with a trailing slash.

## Local development without Entra ID

In the `Development` environment with no `AzureAd:ClientId`, the API uses the Development scheme: every request is signed in as `local-developer` (change with `Authentication:Development:UserId`), which is always allowed. The Compose `app` profile runs the API container this way. To try real tokens locally, set `AzureAd:ClientId` and your user ID in `Access:AllowedUsers` in the API's user secrets.
