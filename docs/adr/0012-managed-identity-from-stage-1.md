# 0012. Managed identity and RBAC for Azure resources from Stage 1

- **Status:** Accepted
- **Date:** 2026-12-18
- **Supersedes:** the configuration bullet of [ADR 0004](0004-azure-container-apps-hosting.md) ("Container Apps secrets in Stages 1–4; Managed Identity and Key Vault replace secrets in Stage 5"). The rest of ADR 0004 stands.

## Context

The API and the OCR worker run as container apps from Stage 1 (ADR 0004) and need to reach Blob Storage, Service Bus and Azure SQL Database. The original roadmap kept Managed Identity for Stage 5, so Stages 1–4 would have used connection strings with account keys, SAS keys and SQL passwords, stored as Container Apps secrets.

Two different identities are involved, and they solve different problems:

- **Inbound (panel or client → API):** the API app registration in Entra ID (ADR 0006). It defines the audience and scope that the panel requests a token for. The API never signs in with it and has no secret for it; it only validates tokens issued for it. This does not change.
- **Outbound (API or worker → Azure resources):** a managed identity attached to the container app, with Azure RBAC roles on the resources it uses. No password, key or connection-string secret is involved.

Facts checked on Microsoft Learn (December 2026):

- Managed identities are free. Container apps support system-assigned and user-assigned identities, and the Azure Identity library for .NET obtains tokens for them.
- Container Apps KEDA scale rules for Azure Service Bus can authenticate with a managed identity instead of a secret (supported through ARM, Terraform and the CLI, not the portal).
- Azure SQL Database accepts Entra tokens from managed identities; `Microsoft.Data.SqlClient` supports `Authentication=Active Directory Managed Identity` in the connection string, which works with EF Core.
- Role assignments can take a while to propagate after they are created; user-assigned identities can be created and granted roles before the app that uses them.

Cost of adopting it now: zero. Effort in Terraform: a few extra resources per app. Cost of adopting it later: replacing every connection string, rotating keys that were already deployed, and changing configuration code in both deployables.

## Decision

- **From Stage 1, the API and the OCR worker authenticate to Azure resources with managed identities and RBAC**, not with connection strings, account keys, SAS keys or SQL passwords.
- **One user-assigned managed identity per container app** (`id-docintel-api`, `id-docintel-worker-ocr`), created by Terraform. User-assigned rather than system-assigned, so that role assignments and database users exist before the app's first revision starts, and survive the app being recreated.
- **Role assignments at the narrowest scope that works:**

  | Identity | Resource | Role | Scope |
  |---|---|---|---|
  | API | Blob Storage | Storage Blob Data Contributor | documents container |
  | API | Service Bus | Azure Service Bus Data Sender | `document-processing` queue |
  | API | Azure SQL | `db_datareader`, `db_datawriter` (database roles) | database |
  | Worker | Blob Storage | Storage Blob Data Reader | documents container |
  | Worker | Service Bus | Azure Service Bus Data Receiver | `document-processing` queue |
  | Worker | Azure SQL | `db_datareader`, `db_datawriter` (database roles) | database |
  | Worker | Document Intelligence (task 15) | Cognitive Services User | Document Intelligence resource |

  The worker's KEDA scale rule uses the worker identity. Microsoft's KEDA examples grant Azure Service Bus Data Owner because the scaler reads queue runtime properties; Stage 1 task 13 checks whether Data Receiver is enough and, if not, grants Data Owner on the queue only.
- **Azure SQL uses Microsoft Entra authentication only** (SQL authentication disabled on the logical server). The server's Entra admin is an Entra group that contains the owner and the deployment identity (ADR 0011), so migrations and user creation can run from GitHub Actions. Database users for the two app identities are created by the migration step, preferably with `CREATE USER [...] WITH SID = <client id>, TYPE = E`, which needs no Microsoft Graph lookup; if that is not accepted, the server gets an identity with the Directory Readers role so `FROM EXTERNAL PROVIDER` works for a service principal.
- **Application code** takes an endpoint (Blob service URI, Service Bus fully qualified namespace, SQL server name) and a `TokenCredential`. In Azure that is `ManagedIdentityCredential` with the identity's client ID passed explicitly (deterministic, no credential-chain probing); the client ID is ordinary configuration, not a secret.
- **Local development is unchanged.** Azurite, the Service Bus emulator and the SQL Server container do not accept Entra tokens, so locally the same adapters take emulator connection strings from user secrets or `.env`. Configuration chooses: a connection string if one is set, otherwise endpoint plus token credential.
- **What still needs a secret in Stage 1:** only the GHCR pull token (ADR 0009), because GHCR does not accept Azure managed identities. It stays a Container Apps secret until Key Vault arrives in Stage 5. The Application Insights connection string is configuration (it lets a client send telemetry but not read it), not a secret.
- **Key Vault and App Configuration stay in Stage 5.** With managed identity there are no Azure resource secrets left for them to hold in Stage 1.
- **Unchanged:** the API app registration and token validation for inbound calls (ADR 0006); GitHub Actions OIDC for deployments (ADR 0011).

## Alternatives considered

| Option | Why not |
|---|---|
| Connection strings in Container Apps secrets until Stage 5 (the original plan) | Long-lived keys and a SQL password deployed for four stages, then a migration to remove them. Managed identity costs nothing and is simple in Terraform. |
| System-assigned identities | Created with the app, so role assignments and SQL users can only be added after the first deployment; lost when the app is recreated. |
| One shared user-assigned identity for both apps | Simpler, but the API would get receive rights and the worker send rights it does not need. |
| `DefaultAzureCredential` in Azure | Works, but probes several credential sources in turn; Microsoft recommends a specific credential in production. It may still be used for optional local runs against real Azure resources. |
| Key Vault for connection strings in Stage 1 | Adds a service and still leaves keys to rotate; managed identity removes the keys instead. |

## Consequences

- No connection strings, keys or SQL passwords for Azure resources exist in Container Apps, GitHub or the repository from Stage 1. NFR-SEC-3 and NFR-SEC-7 are updated accordingly.
- The deployment identity needs the right to create role assignments on the project's resource group (User Access Administrator or Role Based Access Control Administrator, constrained to the roles above where possible), in addition to Contributor (ADR 0011 already allows for this).
- Terraform needs an `azuread`-level step or a pre-created Entra group for the SQL Entra admin; Stage 1 task 13 documents it.
- Role propagation delays can make the first minutes after a fresh `terraform apply` fail with authorization errors; the runbook notes this and the worker retries.
- Adapters must be written for both modes (connection string locally, endpoint plus credential in Azure) and covered by tests for the configuration switch.
- A later direct-to-Blob upload (Stage 1 risk table) would use a **user delegation SAS** signed with the API's managed identity, not an account-key SAS.
- Managed identity, Entra authentication to Azure SQL and RBAC are practised from Stage 1 instead of Stage 5.
