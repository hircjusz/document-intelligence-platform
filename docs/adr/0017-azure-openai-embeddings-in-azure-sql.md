# 0017. Azure OpenAI embeddings, stored in Azure SQL and searched exactly

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

Search by meaning and answers with cited pages (requirement SRCH-8, [plan](../plans/rag.md)) need an embedding model, a place for the vectors and a way to search them. Documents are mostly Polish and can hold personal data. Cost must stay near zero (ADR 0007), and no Azure keys are deployed (ADR 0012).

Facts checked on 2026-12-22:

- Azure has no free hosted embedding model that we found. `text-embedding-3-small` costs 0.022 USD per 1M tokens in the EU data zone and 0.02 USD globally; it retires on 2028-02-09.
- In Poland Central it is offered as Global Standard and Data Zone Standard, not as a regional deployment.
- The `vector` type and `VECTOR_DISTANCE` are generally available in Azure SQL Database and SQL Server 2025. Vector indexes are still in preview in SQL Server 2025, which local development uses. Microsoft recommends exact search below about 50,000 vectors.

## Decision

- **Model:** Azure OpenAI `text-embedding-3-small` (chosen by the owner), full 1,536 dimensions, no automatic version upgrade.
- **Deployment type:** Data Zone Standard, so text is processed only in the EU.
- **Access:** Entra ID only, with the role Cognitive Services OpenAI User for each app identity on this one account; key access is disabled.
- **Store and search:** vectors in Azure SQL next to the page text, searched exactly with `VECTOR_DISTANCE`.
- The API does not reveal the model or vendor (ADR 0001), and the feature is off when it is not configured.

## Alternatives considered

| Option | Why not |
|---|---|
| Open model inside the worker (for example `mmlw-retrieval-e5-small`) | No token fee, but more memory, container time and slower cold starts. |
| `text-embedding-3-large` | 6.5 times the price. It is the fallback if the quality check on Polish text fails, and it has a regional deployment in Poland Central. |
| Global Standard deployment | May process text outside the EU and saves only 0.002 USD per 1M tokens. |
| Azure AI Search or another vector store | A second store to pay for and keep in sync; Azure SQL is enough at this size. |
| Vector index now | Preview in the local SQL Server, and not needed at about 30,000 vectors. |

## Consequences

- Document text and search queries are sent to the project's Azure OpenAI account.
- Changing the model or its dimensions means embedding every page again.
- Above about 50,000 vectors, or if exact search uses too much of the free database allowance, revisit shorter vectors or a vector index.
