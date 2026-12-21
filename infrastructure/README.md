# infrastructure

| Folder | Purpose |
|---|---|
| `terraform/` | Azure resources as code, one root per concern: `entra-id` (app registrations, deployment identity, SQL admin group), `bootstrap` (state storage, environment resource group, deployment rights), `dev` (the Stage 1 environment); runbook in `docs/deploy/stage-1-azure.md` |
| `docker/` | Dockerfiles for the API (`api`), the OCR worker (`worker-ocr`) and the EF Core migrations bundle (`migrations`); the local SQL Server image and the Service Bus emulator config |
| `kubernetes/` | AKS manifests (stage 4, lab only) |

Local development uses `docker-compose.yml` in the repo root. Provision Azure resources only for the stage that needs them (see Cost rules in `CLAUDE.md`).
