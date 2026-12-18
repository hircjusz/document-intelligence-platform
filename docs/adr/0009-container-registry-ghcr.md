# 0009. Container registry: GitHub Container Registry; ACR only in a lab

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

Container Apps pull images from a registry. Options:

- **GitHub Container Registry (GHCR)**: free for this use, integrated with GitHub Actions (`GITHUB_TOKEN` can push), no Azure resource to pay for.
- **Azure Container Registry (ACR) Basic**: billed per day while it exists (small but non-zero); integrates with Managed Identity pulls and **ACR Tasks**, which are explicit AI-200 skills.

The cost rule (ADR 0007) favours GHCR. The learning goal needs hands-on ACR, but the product does not.

## Decision

- The product uses **GHCR in all stages.** CI builds and pushes `ghcr.io/<owner>/document-intelligence-api`, `.../document-intelligence-worker-ocr` and `.../document-intelligence-migrations`, tagged with the commit SHA (`sha-<full SHA>`, the tag deployments use), plus a moving `main` tag and version tags for `v*` git tags; no `latest`. Workflow and details: [docs/deploy/container-images.md](../deploy/container-images.md). Container Apps pull with a read-only registry credential stored as a Container Apps secret (or the packages are public if the owner prefers).
- **ACR is practised in a time-boxed lab** in Stage 4: create an ACR Basic registry, import or build the same images with ACR Tasks, pull them with Managed Identity into a throwaway container app or the AKS lab, then delete the registry. Notes go in `docs/ai-200/`.

## Alternatives considered

| Option | Why not |
|---|---|
| ACR Basic for the product (from Stage 1 or Stage 4) | Daily charge for no product feature; GHCR already covers build, store and versioning. |
| Docker Hub | Pull rate limits, no advantage over GHCR. |

## Consequences

- One registry secret (GHCR pull token) stays in the Container Apps configuration. In Stage 5 it moves to Key Vault, since Managed Identity cannot authenticate to GHCR.
- Terraform takes the registry server and credentials as variables, so switching to ACR later is a configuration change if a real need appears (for example private networking or geo-replication); that would be a new ADR superseding this one.
