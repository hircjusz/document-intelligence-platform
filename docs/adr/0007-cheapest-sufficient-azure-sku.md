# 0007. Always pick the cheapest Azure service or SKU that is still sufficient

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

This is a self-funded product and a learning project. Azure services are easy to over-provision, and costs that run while nobody uses the system are pure waste.

## Decision

- For every service, pick the **cheapest option that still works for the current stage**: free tiers and free grants first (Azure SQL Database free offer, Document Intelligence F0, Container Apps Consumption, Static Web Apps Free, Entra ID app registrations, GitHub Container Registry), then consumption/serverless or Basic/Standard.
- Go higher only when a **measured limit** or a **required feature** forces it; record the reason (an ADR for anything non-trivial).
- In Terraform, every SKU is a **variable whose default is the cheap value**.
- Do not provision a service before its stage needs it (see the cost table in CLAUDE.md). Azure resources for exercises are created for the exercise and torn down afterwards; local development uses Docker Compose.
- Each stage's plan lists the Azure resources it adds and their expected monthly cost.

## Alternatives considered

| Option | Why not |
|---|---|
| Size for expected production load up front | No production load exists; costs money for idle capacity. |
| Decide case by case without a rule | Leads to drift; the rule makes reviews quick. |

## Consequences

- Some free tiers impose functional limits that shape the design (for example Document Intelligence F0 processes only the first two pages and files up to 4 MB; see ADR 0008).
- Upgrades are deliberate and documented, which doubles as AI-200 practice in comparing SKUs.
