# 0003. Azure SQL Database (free tier) as the primary store

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The platform stores document metadata, categories, per-page OCR text, and needs full-text search in Stage 1 and vector search for embeddings in Stage 3. Cost must stay near zero while it is a learning project. The owner works in the Microsoft stack and explicitly ruled out PostgreSQL.

Azure SQL Database offers a free offer (serverless General Purpose, 100,000 vCore seconds and 32 GB data per database per month) that pauses when the allowance runs out. Azure SQL supports full-text search (catalogs, `CONTAINS`/`FREETEXT`, accent-insensitive catalogs, a Polish word breaker, LCID 1045) and a native `vector` type for embeddings.

## Decision

- **Azure SQL Database, free offer**, is the primary store: metadata, per-page OCR text, full-text index, and in Stage 3 embeddings in the native `vector` type.
- **EF Core with the SQL Server provider.** Full-text catalog and index are created in migrations with raw SQL.
- The full-text catalog is created with `ACCENT_SENSITIVITY = OFF`, and searchable text is stored per page so a hit can report its page.
- **Local development uses a SQL Server 2025 Linux container** with Full-Text Search installed (`mssql-server-fts`; the stock image does not include it, so the repo builds a small derived image).
- The application does not hold connections to Azure SQL when idle (connection pooling with short lifetimes, no polling against the database), because open connections block auto-pause and burn the free allowance. Day-to-day development runs against the local container.

## Alternatives considered

| Option | Why not |
|---|---|
| Azure Database for PostgreSQL + pgvector | Ruled out by the owner; Microsoft-stack focus. (AI-200 covers PostgreSQL; that part is practised in a lab outside this repo, see `docs/ai-200/`.) |
| Cosmos DB as the primary store | Poor fit for relational metadata and full-text search; it arrives in Stage 3 for a specific purpose (change feed). |
| Azure AI Search for full-text in Stage 1 | Extra paid service; SQL full-text is enough for the Stage 1 "find any phrase" goal. |

## Consequences

- One store for metadata and search in Stage 1; no sync between a database and a search index yet.
- Risk: accent-insensitivity in SQL full-text folds accents (`ą`→`a`) but `ł` is a separate letter, not an accented `l`. Whether "platnosci" finds "płatności" must be verified by an integration test; if it fails, the worker also stores a folded copy of each page's text (Polish letters mapped to ASCII) and the search queries that column. See requirement SRCH-3.
  - **Spike result (2026-12-18, Stage 1 task 3):** on SQL Server 2025 (17.0.5065.9, the local container) with the database's default collation (`SQL_Latin1_General_CP1_CI_AS`), a catalog `WITH ACCENT_SENSITIVITY = OFF` and the Polish word breaker (LCID 1045), `CONTAINS` folds every Polish letter, `ł` included: "platnosci" finds "płatności", "zolw" finds "żółw", upper case too. No folded column is needed; search queries the page text directly. For comparison, the `Polish_100_CI_AI` collation does not treat `ł` and `l` as equal in plain comparisons while Latin1 collations do, so a database collation change could alter this: `tests/IntegrationTests/Persistence/FullTextSearchTests.cs` guards the behaviour, and the folded column stays the fallback if it ever fails (including on Azure SQL, to be confirmed at Stage 1 acceptance).
- Free-tier limits (32 GB, vCore seconds) are a hard ceiling; when crossed, a paid serverless tier is chosen and recorded in a new ADR.
- Full-text indexing is asynchronous: a just-completed document may need a few seconds before it is searchable. The status shown to users must account for that (see requirements).
