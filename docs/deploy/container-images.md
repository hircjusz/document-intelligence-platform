# Container images in GitHub Container Registry

The platform's images are built by GitHub Actions and stored in GitHub Container Registry (GHCR), in all stages ([ADR 0009](../adr/0009-container-registry-ghcr.md)). Workflow: [`.github/workflows/images.yml`](../../.github/workflows/images.yml) (Stage 1 task 12).

## Images

| Image | Dockerfile | Runs as |
|---|---|---|
| `ghcr.io/hircjusz/document-intelligence-api` | `infrastructure/docker/api/Dockerfile` | `api` container app (HTTP ingress, port 8080) |
| `ghcr.io/hircjusz/document-intelligence-worker-ocr` | `infrastructure/docker/worker-ocr/Dockerfile` | `worker-ocr` container app (no ingress) |
| `ghcr.io/hircjusz/document-intelligence-migrations` | `infrastructure/docker/migrations/Dockerfile` | one-off migration step of the deployment (task 14) |

The owner segment is the repository owner in lower case. Images are `linux/amd64` only, which is what Container Apps runs.

## When images are built

| Event | What happens |
|---|---|
| Push to `main` that changes an image input (`src/`, the three Dockerfiles, `Directory.*.props`, `global.json`, `dotnet-tools.json`, `.dockerignore`, the workflow) | Build and push all three images |
| Push of a `v*` git tag (for example `v1.2.0`) | Build and push with version tags |
| Manual run (Actions → Container images → Run workflow) | Build and push from the chosen branch |
| Pull request that changes the workflow | Build only, nothing is pushed |

Pull requests that change code do not run this workflow: the `app-images` job in `local-stack.yml` already builds and smoke-tests the same Dockerfiles. Runs on `main` are never cancelled midway; when several merges land close together, GitHub may skip a queued run in favour of the newest one, so not every commit is guaranteed its own image. The newest commit always is.

## Tags

| Tag | Example | Use |
|---|---|---|
| `sha-<full commit SHA>` | `sha-c41bb0c92f81...` | **Deployments use this tag** (or the image digest). It never moves. |
| `main` | `main` | The newest build from `main`; for trying things out, never for deployments |
| `<major>.<minor>.<patch>` and `<major>.<minor>` | `1.2.0`, `1.2` | Only for `v*` git tags |

There is no `latest` tag on purpose: a deployment must always say exactly which build it runs. The run summary of each workflow run lists the pushed digest and tags.

Each image also carries OCI labels (source repository, commit, creation time) and BuildKit provenance and SBOM attestations, stored in the registry next to the image:

```bash
docker buildx imagetools inspect ghcr.io/hircjusz/document-intelligence-api:main --format '{{ json .Provenance }}'
docker buildx imagetools inspect ghcr.io/hircjusz/document-intelligence-api:main --format '{{ json .SBOM }}'
```

## Access

- The workflow pushes with the job's `GITHUB_TOKEN` (`packages: write`); no personal token is stored anywhere.
- GHCR creates each package on the first push, **private**, and links it to this repository through the `org.opencontainers.image.source` label, so the repository's workflows keep write access.
- Pulling a private image needs a token with `read:packages`:

  ```bash
  echo "<token>" | docker login ghcr.io -u <github-user> --password-stdin
  docker pull ghcr.io/hircjusz/document-intelligence-api:main
  ```

- Container Apps pull with a read-only token stored as a Container Apps secret (task 13; it moves to Key Vault in Stage 5, because managed identities cannot authenticate to GHCR). Making the packages public (package settings on GitHub) would remove that secret; that is the owner's choice.

## Housekeeping

Every push adds a `sha-*` tag, and pushes that move `main` leave untagged versions behind. GHCR storage for private packages is covered by the GitHub plan's free allowance; delete old versions on the package page if it ever fills up. An automated cleanup can be added when there is a need.
