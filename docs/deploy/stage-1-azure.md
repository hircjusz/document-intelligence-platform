# Stage 1 Azure environment (dev)

How the Azure environment of Stage 1 is created, changed and torn down ([plan task 13](../plans/stage-1-mvp.md), [ADR 0011](../adr/0011-github-actions-oidc-to-azure.md), [ADR 0012](../adr/0012-managed-identity-from-stage-1.md)). Everything runs in `Subscription 1` only ([README](README.md)).

## What exists

Three Terraform roots in `infrastructure/terraform/`, applied in this order:

| Root | Applied by | State | Creates |
|---|---|---|---|
| `entra-id` | owner, once | local (git-ignored) | app registrations `docintel-api` and `docintel-panel` ([entra-id.md](entra-id.md)); deployment identity `docintel-github-deploy` with an OIDC federated credential for the `dev` GitHub environment; Entra group `docintel-sql-admins` (owner + deployment identity) |
| `bootstrap` | owner, once | local (git-ignored) | `rg-docintel-tfstate` with storage account `stdocinteltf97584f` (container `tfstate`, Entra auth only, versioning); empty `rg-docintel-dev`; role assignments below |
| `dev` | GitHub Actions (owner for the first apply or break-glass) | `dev.tfstate` in the state account | everything in `rg-docintel-dev` (table below) |

Resources of `rg-docintel-dev` (region Poland Central unless noted):

| Resource | Name | SKU / setting |
|---|---|---|
| Log Analytics workspace | `log-docintel-dev` | PerGB2018, 30 days, daily cap 0.5 GB |
| Application Insights | `appi-docintel-dev` | workspace-based, local auth disabled (Entra only) |
| Storage account | `stdocinteldev97584f` | Standard LRS, Hot, shared keys disabled; private container `documents`; 7-day soft delete |
| Service Bus namespace | `sb-docintel-dev-97584f` | Basic, SAS (local auth) disabled; queue `document-processing` (lock 5 min, max delivery 5, TTL 14 days, dead-lettering on expiry) |
| SQL logical server | `sql-docintel-dev-97584f` | Entra-only authentication, admin `docintel-sql-admins`; firewall: Azure services only |
| SQL database | `DocumentIntelligence` | free offer (GP_S_Gen5_2, 32 GB), `AutoPause` when the monthly allowance runs out |
| Azure OpenAI account | `oai-docintel-dev-97584f` | S0 (pay per token), key access disabled; deployment `text-embedding-3-small`, `DataZoneStandard` (EU), 100K tokens per minute ([ADR 0017](../adr/0017-azure-openai-embeddings-in-azure-sql.md)) |
| Azure Cosmos DB account | `cosmos-docintel-dev-97584f` | Free tier (one per subscription), throughput capped at 1,000 RU/s, keys disabled; database `docintel`, container `chats`, items deleted after 30 days ([ADR 0020](../adr/0020-chats-in-cosmos-db.md)) |
| Managed identities | `id-docintel-api`, `id-docintel-worker-ocr` | user-assigned, roles below |
| Container Apps environment | `cae-docintel-dev` | built-in Consumption workload profile only (per-second billing, scale to zero), logs to Log Analytics |
| Container app | `ca-docintel-api` | external ingress on 8080, 0.5 vCPU / 1 GiB, 0–2 replicas |
| Container app | `ca-docintel-worker-ocr` | no ingress, 1 vCPU / 2 GiB, 0–2 replicas, KEDA `azure-servicebus` rule (5 messages per replica) with the worker identity |
| Static Web App | `stapp-docintel-dev` | Free, East US 2 (Static Web Apps is offered in few regions and West Europe refused new customers; the content is served from the global edge) |

SKUs and sizes are variables in `infrastructure/terraform/dev/variables.tf` with these cheap values as defaults. Non-secret IDs (API client ID, SQL admin group, allowlist) are in `infrastructure/terraform/dev/terraform.tfvars`, which is committed.

### Identities and roles

| Principal | Role | Scope |
|---|---|---|
| `id-docintel-api` | Storage Blob Data Contributor | container `documents` |
| `id-docintel-api` | Azure Service Bus Data Sender | queue `document-processing` |
| `id-docintel-api`, `id-docintel-worker-ocr` | Monitoring Metrics Publisher | Application Insights |
| `id-docintel-worker-ocr` | Storage Blob Data Reader | container `documents` |
| `id-docintel-worker-ocr` | Azure Service Bus Data Receiver (also for the KEDA rule) | queue `document-processing` |
| `id-docintel-api`, `id-docintel-worker-ocr` | Cognitive Services OpenAI User | Azure OpenAI account |
| `id-docintel-api` | Cosmos DB Built-in Data Contributor (a role of Cosmos DB, not Azure RBAC) | container `chats` |
| owner | Cognitive Services OpenAI User (local quality checks) | `rg-docintel-dev` |
| `docintel-github-deploy` | Contributor | `rg-docintel-dev` |
| `docintel-github-deploy` | Role Based Access Control Administrator, with a condition: only the app data roles above, only for service principals | `rg-docintel-dev` |
| `docintel-github-deploy` | custom role "docintel Static Web Apps operation status reader" (`Microsoft.Web/locations/*/read`: Terraform polls Static Web Apps operations at subscription scope) | subscription |
| `docintel-github-deploy`, owner | Storage Blob Data Contributor | container `tfstate` |
| `docintel-sql-admins` (owner, `docintel-github-deploy`) | Entra admin | SQL server |

Database users for the two app identities (`db_datareader`, `db_datawriter`) are created by the migration step of the deployment pipeline (task 14).

### Container app configuration

The apps get endpoints and their identity's client ID as plain environment variables, never keys or connection strings: `Storage__Blob__ServiceUri`, `Messaging__ServiceBus__FullyQualifiedNamespace`, `Sql__Server`, `Sql__Database`, `Embeddings__Endpoint`, `Embeddings__Model`, `Chat__Cosmos__Endpoint` (API only), the matching `*__ManagedIdentityClientId`, `APPLICATIONINSIGHTS_CONNECTION_STRING` with `AzureMonitor__ManagedIdentityClientId`; the API also `AzureAd__ClientId`, `Access__AllowedUsers` and `Cors__AllowedOrigins__0` (the Static Web App origin). The only secret is the GHCR pull token (`ghcr-pull-token`, ADR 0009), and only when `TF_VAR_ghcr_pull_token` is set.

Terraform creates each app with a placeholder image (`mcr.microsoft.com/dotnet/samples:aspnetapp`) and then ignores the image: the **Deploy** workflow rolls out `ghcr.io/hircjusz/document-intelligence-*:sha-<commit>`. Both apps have HTTP probes on port 8080: liveness `/health/live`, readiness `/health/ready` (every 30 s, up to 10 failures, so a replica waits for a paused free database to resume).

## Create from a clean subscription

Prerequisites: Azure CLI, Terraform ≥ 1.9, `gh`. Resource providers `Microsoft.App`, `Microsoft.CognitiveServices`, `Microsoft.OperationalInsights`, `Microsoft.Insights`, `Microsoft.ManagedIdentity`, `Microsoft.ServiceBus`, `Microsoft.Sql`, `Microsoft.Storage` and `Microsoft.Web` registered (`az provider register --namespace <name>`); the deployment identity cannot register them.

```bash
# 0. the right account and subscription, every time (never the Legisratios tenants)
az account show --query "{name:name, id:id, user:user.name, tenant:tenantId}" -o table
az account set --subscription 97584fee-0207-41e6-b614-a4692178600c
TENANT_ID=$(az account show --query tenantId -o tsv)

# 1. Entra ID: app registrations, deployment identity, SQL admin group
cd infrastructure/terraform/entra-id
terraform init && terraform apply -var "tenant_id=$TENANT_ID"
terraform output        # api_client_id, sql_admin_group_*, github_deploy_client_id

# 2. state storage, rg-docintel-dev and the deployment identity's rights
cd ../bootstrap
terraform init && terraform apply

# 3. the environment (values from step 1 in dev/terraform.tfvars)
cd ../dev
terraform init && terraform apply
terraform output        # panel_url, api_url, ...

# 4. the panel URL as a redirect URI of the panel registration: put panel_url into the
#    spa_redirect_uris default in entra-id/variables.tf, then
cd ../entra-id
terraform apply -var "tenant_id=$TENANT_ID"
```

The current environment: API `https://ca-docintel-api.salmonsand-3df6fcf4.polandcentral.azurecontainerapps.io`, panel `https://proud-tree-03da97e0f.5.azurestaticapps.net/` (already a redirect URI and the API's CORS origin).

GitHub setup (once):

```bash
gh variable set AZURE_CLIENT_ID --body "<github_deploy_client_id>"
gh variable set AZURE_TENANT_ID --body "$TENANT_ID"
gh variable set AZURE_SUBSCRIPTION_ID --body 97584fee-0207-41e6-b614-a4692178600c
gh secret set GHCR_PULL_TOKEN   # optional: a token with read:packages only
```

The federated credential matches GitHub's subject claim, which carries immutable owner and repository IDs (`repo:hircjusz@8265924/document-intelligence-platform@1500592192:environment:dev`, variable `github_oidc_subject_repository` in `entra-id`). If sign-in fails with `AADSTS700213`, copy the "subject claim" line from the `azure/login` log into that variable and apply `entra-id` again.

The `dev` environment exists in the repository settings and accepts deployments from `main` only. Required reviewers are not available for private repositories on the free GitHub plan, so the approval gate is the manual start of the apply (below).

## Change the environment

1. Edit `infrastructure/terraform/dev` in a pull request. The **Infrastructure** workflow checks formatting and validates every root; pull request jobs have no Azure access.
2. After the merge, a push to `main` runs `terraform plan` in the `dev` environment; the plan summary is on the run page.
3. Apply: GitHub → Actions → **Infrastructure** → Run workflow on `main` with **apply** ticked. It plans again and applies exactly that plan.

When the environment needs a role that the deployment identity may not grant yet, add its ID to `grantable_role_ids` in `bootstrap` and apply that root from the owner's machine first (`terraform apply` in `infrastructure/terraform/bootstrap`, after the account check above); otherwise the apply fails with an authorization error on the role assignment.

A local plan without `TF_VAR_ghcr_pull_token` shows the registry and its secret being removed from both apps; set the variable (or leave applying to the workflow, which has the secret). The owner can also run `terraform plan`/`apply` locally in `infrastructure/terraform/dev` after the account check above (the state is locked while a run holds it).

## Panel on a custom domain

The panel is also served at `https://doc-intelligence.dariuszuchman.pl/` (variable `panel_custom_domain` in `dev/terraform.tfvars`). Requirements, in this order:

1. DNS (the owner's zone at hostido): `doc-intelligence  CNAME  proud-tree-03da97e0f.5.azurestaticapps.net.`
2. Once it resolves (`nslookup -type=CNAME doc-intelligence.dariuszuchman.pl`), run **Infrastructure** with apply: it adds the custom domain to the Static Web App (validated through the CNAME; free managed certificate) and the origin to the API's `Cors__AllowedOrigins__1`.
3. The host is a SPA redirect URI of `docintel-panel` (`spa_redirect_uris` in `entra-id`). The panel uses its current origin as the redirect URI, so no rebuild is needed.

## Deploy a build

GitHub → Actions → **Deploy** → Run workflow on `main` (optionally with a full commit SHA; empty = the newest `main` commit whose images the Container images workflow pushed). In the `dev` environment, signed in over OIDC, it:

1. admits the runner's IP to the SQL firewall with a temporary rule (removed at the end, also on failure);
2. runs the `migrations` image of that commit against `DocumentIntelligence`, signed in as the deployment identity (a member of `docintel-sql-admins`) through workload identity federation (`Authentication=Active Directory Default` with a GitHub OIDC token file); retried while the free database resumes;
3. creates the database users `id-docintel-api` and `id-docintel-worker-ocr` if missing (`CREATE USER ... WITH SID = <client ID as bytes>, TYPE = E`, no Graph lookup) and adds them to `db_datareader` and `db_datawriter`;
4. sets the worker and API images to `sha-<commit>` and waits for `/health/ready` on the API;
5. builds the panel of the same commit (`VITE_AUTH_MODE=entra`, `VITE_API_BASE_URL` = the API URL, panel client ID and API scope) and uploads `dist/` to `stapp-docintel-dev` with its deployment token (read at run time, never stored).

The container apps pull from GHCR with the `ghcr-pull-token` secret, which Terraform sets from the `GHCR_PULL_TOKEN` repository secret: after adding or rotating that secret, run **Infrastructure** with apply before **Deploy**.

## After a fresh apply

- Role assignments can take a few minutes to propagate; the first minutes may show authorization errors in the app logs. The worker retries.
- The apps run the placeholder image (and fail their health probes) until the **Deploy** workflow deploys real images and creates the database users.
- Add the user IDs that may use the panel to `allowed_users` in `terraform.tfvars` ([entra-id.md](entra-id.md#finding-a-users-id-for-the-allowlist)).
- To connect to the database from your machine (for example with SSMS, Entra MFA sign-in), add your IP to `sql_client_ip_ranges` temporarily and disconnect when done: open connections keep the free database awake and use its allowance.

## Tear down

```bash
az account show --query "{name:name, id:id, user:user.name}" -o table   # Subscription 1?
cd infrastructure/terraform/dev && terraform destroy
# optional, everything else:
cd ../bootstrap && terraform destroy      # state account and rg-docintel-dev (deletes all state)
cd ../entra-id && terraform destroy -var "tenant_id=<tenant>"   # client IDs change if recreated
```

`terraform destroy` in `dev` leaves `rg-docintel-dev` (bootstrap owns it) and the state account, so the environment can be recreated with one apply. The free SQL database counts against the subscription's 10 free databases only while it exists. A deleted Azure OpenAI account stays recoverable for 48 hours and blocks its name; to recreate the environment sooner, purge it as the owner (`az cognitiveservices account purge`). Soft-deleted blobs in the documents account disappear with the account.

## Expected cost (checked 2026-12-21)

| Resource | Idle month |
|---|---|
| Container Apps (min 0 replicas) | 0, within the monthly free grant |
| Azure SQL Database free offer | 0 within 100,000 vCore seconds and 32 GB; pauses instead of billing |
| Static Web Apps Free | 0 |
| Service Bus Basic | ~0.05 USD per million operations; KEDA polls the queue, so a few cents |
| Storage (LRS, Hot) | cents for a few GB |
| Log Analytics / Application Insights | 0 within 5 GB/month free ingestion; capped at 0.5 GB/day |
| Azure OpenAI (checked 2026-12-22) | 0; about 0.022 USD per 1M tokens embedded |
| Azure Cosmos DB | 0 (free tier) |
| Managed identities, role assignments, Entra objects | 0 |

Prices change; check the Azure pricing pages before a long-running deployment.
