# infrastructure

| Folder | Purpose |
|---|---|
| `terraform/` | Azure resources as code, one module per service, environments as separate root configs |
| `docker/` | Dockerfiles and container config for the API and workers |
| `kubernetes/` | AKS manifests (stage 4, lab only) |

Local development uses `docker-compose.yml` in the repo root. Provision Azure resources only for the stage that needs them (see Cost rules in `CLAUDE.md`).
