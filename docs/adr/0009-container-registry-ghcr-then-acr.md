# 0009. Container registry: GitHub Container Registry first, Azure Container Registry from Stage 4

- **Status:** Proposed (awaiting the owner's confirmation)
- **Date:** 2026-12-17

## Context

Container Apps pull images from a registry. Options:

- **GitHub Container Registry (GHCR)**: free for this use, integrated with GitHub Actions (`GITHUB_TOKEN` can push), no Azure resource to pay for.
- **Azure Container Registry (ACR) Basic**: paid per day (small but non-zero), integrates with Managed Identity pulls and **ACR Tasks**, which are explicit AI-200 skills.

The cost rule (ADR 0007) favours GHCR; the learning goal needs ACR at some point.

## Decision (proposed)

- **Stage 1–3: GHCR.** CI builds and pushes `ghcr.io/<owner>/document-intelligence-api` and `.../worker-ocr`, tagged with the commit SHA. Container Apps pull with a registry credential stored as a Container Apps secret (a read-only token), or the packages are public if the owner prefers.
- **Stage 4: ACR Basic**, introduced with ACR Tasks, image builds in Azure and Managed Identity pulls (the Stage 4 learning goal).

## Alternatives considered

| Option | Why not |
|---|---|
| ACR Basic from Stage 1 | Costs from day one for no Stage 1 feature. |
| Docker Hub | Pull rate limits, no advantage over GHCR. |

## Consequences

- One extra secret (GHCR pull token) in Stages 1–3, removed when ACR with Managed Identity arrives.
- Terraform takes the registry server and credentials as variables so switching to ACR is a configuration change.
- If the owner rejects this, a superseding ADR records ACR Basic from Stage 1 and its cost.
