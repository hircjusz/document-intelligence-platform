# 0011. Deploy to Azure from GitHub Actions with OIDC workload identity federation

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

Terraform and deployments need to authenticate to Azure. A service principal with a client secret would have to live somewhere: in GitHub secrets, or in the cloud development environment, where environment variables are stored as plain text. Client secrets also expire and must be rotated.

Microsoft Entra ID supports workload identity federation: an app registration (or user-assigned managed identity) trusts tokens that GitHub Actions issues for a given repository, branch or environment, and exchanges them for short-lived Azure tokens. No secret is stored anywhere.

## Decision

- All Azure changes (Terraform `plan`/`apply`, image updates, migrations, Static Web Apps deploys) run in **GitHub Actions**, authenticated with **OIDC workload identity federation** (`azure/login` with `client-id`, `tenant-id`, `subscription-id`; workflow permission `id-token: write`).
- One app registration for deployment, with federated credentials scoped to this repository: the `main` branch and a GitHub environment (for example `dev`) that requires manual approval before `apply`.
- Its role assignments are as narrow as the work allows: Contributor on the project's resource group(s), plus a role-assignment right only where Terraform must grant roles (narrowed later, in Stage 5).
- Client ID, tenant ID and subscription ID are not secrets; they are stored as GitHub variables. **No client secret exists.**
- Claude sessions and other development environments do not hold Azure credentials. They write Terraform and workflows; Actions applies them.

## Alternatives considered

| Option | Why not |
|---|---|
| Service principal with client secret in GitHub secrets | Long-lived secret to rotate and protect. |
| Client secret in the cloud dev environment | Environment variables are stored as plain text. |
| Running Terraform from a developer machine | Not reproducible, credentials on laptops, no review gate. |

## Consequences

- Setup is a one-time step (app registration, federated credentials, role assignments, Terraform state storage), documented in `docs/deploy/` with Stage 1 task 13.
- Every Azure change goes through a pull request and an Actions run, which leaves an audit trail.
- Exploratory work in Azure from a Claude session is not possible by default; it would need a separate, explicitly approved setup.
