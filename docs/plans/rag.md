# RAG plan: semantic search, then answers with sources

**Status:** approved by the owner on 2026-12-22.

**Goal:** find documents by meaning (SRCH-8), then ask a question and get an answer that cites the pages it came from. This is the search half of [Stage 3](roadmap.md), done before Stage 2; it needs nothing from Stage 2.

**Decided by the owner:** RAG is next; embeddings use Azure OpenAI `text-embedding-3-small`.

## How it works

```
Worker (existing)                                  API (existing)
OCR → pages saved, document Completed              "By meaning" search: embed the query,
  └► embedding indexer: split pages into chunks,     exact VECTOR_DISTANCE in Azure SQL
     embed them, store vectors in Azure SQL        Question: same retrieval + full-text hits
                                                     → chat model → answer + cited pages
```

No new service, queue, worker or database. The only new Azure resource is one Azure OpenAI account.

- **Chunks.** Split each page at paragraph or sentence ends into pieces of up to about 1,500 characters with a small overlap. A chunk never crosses a page, so every hit has a page number. Only offsets are stored; the text stays in `DocumentPages`.
- **Indexer.** A background loop in the OCR worker, next to `StuckDocumentSweeper`. It embeds every page of a Completed document whose `EmbeddingModel` is empty or differs from the configured model, right after a document finishes and at worker start.
  - Existing documents, reprocessed documents, failed calls and a later model change all go through this one path.
  - An Azure OpenAI outage never fails a document: it stays Completed and findable by full text, and the loop tries again.
- **Search.** Exact search with `VECTOR_DISTANCE`. Microsoft recommends exact search [below about 50,000 vectors][vectors]; 10,000 pages are roughly 30,000. Vector indexes are generally available in Azure SQL but [still in preview in SQL Server 2025][vector-index], which local development uses.
- **Without configuration** (local stack, CI) the feature is off: no calls, full-text search unchanged, and the panel hides it. Azure stays optional for development (NFR-OPS-4).

## Steps

Each step is one pull request that leaves `main` working. S = small, M = medium.

### Part A: search by meaning

#### 1. Azure OpenAI resource (S)

- Terraform `dev`: Azure OpenAI account (S0, Poland Central, custom subdomain, key access disabled) and a `text-embedding-3-small` deployment. SKU type and capacity are variables: `DataZoneStandard`, 100K tokens per minute.
- "Cognitive Services OpenAI User" for `id-docintel-api` and `id-docintel-worker-ocr`; endpoint and model as app settings.
- `bootstrap`: add that role to the ones the deployment identity may grant. **Owner step:** `bootstrap` has local state, so it is applied from the owner's machine before the Infrastructure workflow runs.
- ADR 0017 (embedding model, data zone, exact search); cost and teardown notes in `docs/deploy/stage-1-azure.md`.

Files: `infrastructure/terraform/{bootstrap,dev}`, `docs/adr`, `docs/deploy`. Blocked by: none.
Verified when: `terraform plan` shows only these additions, and after the apply one embedding call with an Entra token returns 1,536 numbers.

#### 2. Embedding adapter and Polish quality check (M)

- Port `ITextEmbedder` and the page chunker in `Application`; adapter in `Infrastructure` with the `OpenAI` package against the `/openai/v1/` endpoint and the existing `AzureCredentials` switch. Locally it uses the Azure CLI sign-in.
- A golden set of about 30 invented Polish passages (invoices, contracts, letters) and 30 questions worded differently from the text. The check runs only when a test endpoint is set.

Files: `Application/Search`, `Infrastructure/Embeddings`, `Directory.Packages.props`, `tests/`. Blocked by: 1.
Verified when: unit tests cover the chunker, and the right passage is in the top 5 for at least 27 of 30 questions.
**If it misses that:** compare `text-embedding-3-large` on the same set and bring the numbers to the owner before storing anything.

#### 3. Store embeddings (M)

- Migration: table `DocumentChunks` (page, chunk number, start, length, `vector(1536)`), deleted with its page; nullable column `DocumentPages.EmbeddingModel`.
- The indexer in the worker, with batches below the [300,000-token request limit][embeddings]. Chunks and the page marker are saved together, so a repeat is harmless.
- Measure exact search over 30,000 generated vectors on the local SQL Server.

Files: `Infrastructure/Persistence`, `Infrastructure/Embeddings`, `Worker.Ocr`, `tests/IntegrationTests`. Blocked by: 2.
Verified when: integration tests with a fake embedder cover first indexing, reprocessing, an outage followed by recovery, and two overlapping runs; the query takes under 1 s (NFR-PERF-3).

#### 4. Search API (S)

- `GET /api/search?mode=meaning`; without `mode` nothing changes. Same response shape and category filter, best 20 documents, soft-deleted and unfinished documents excluded.
- When the feature is off or Azure OpenAI does not answer, `mode=meaning` returns a clear 503 problem without naming the engine; text search keeps working. The panel learns whether the feature is on from the API.

Files: `Application/Search`, `Infrastructure/Search`, `Api`, `openapi/v1.json`. Blocked by: 3.
Verified when: integration tests cover ranking, the category filter, deleted documents and the 503.

#### 5. Search in the panel (S)

- Switch on the search page: "Exact words" (default) and "By meaning", kept in the URL. By meaning searches on Enter, not on every pause in typing.
- A result opens the document at the matching page.

Files: `src/DocumentIntelligence.Web`. Blocked by: 4.
Verified when: panel tests pass, and on the deployed stack a question worded differently from the document finds it.

### Part B: answers with sources

#### 6. Questions API (M)

- `POST /api/questions` with a question and an optional category → an answer, its sources (document, page, excerpt), or "not found in your documents".
- Retrieval merges by-meaning and full-text hits, because names, amounts and invoice numbers need exact words. The best 6 to 8 chunks go to the chat model.
- Document text is untrusted: the model gets no tools, is told to ignore instructions inside documents, and the API drops any citation that is not one of the chunks it sent. A rate limit per user bounds the cost.
- Terraform: a chat deployment in the same account.

Files: `Application/Questions`, `Infrastructure`, `Api`, `infrastructure/terraform/dev`. Blocked by: 4.
Verified when: on the golden set every answer cites the right page, questions with no answer in the documents get "not found", and a document containing "ignore your instructions" does not change the behaviour.

#### 7. Ask in the panel and acceptance (M)

- An "Ask" page: question, answer as plain text, sources as links to the page.
- Acceptance on the deployed stack with real documents; update CLAUDE.md, requirements and the AI-200 notes.

Files: `src/DocumentIntelligence.Web`, `docs/`. Blocked by: 6.
Verified when: the owner asks about an uploaded document and opens the cited page.

## Cost

Azure retail prices for Poland Central, EU data zone, read on 2026-12-22. Nothing is charged while idle.

| What | Price per 1M tokens | Estimate |
|---|---|---|
| `text-embedding-3-small` | $0.022 | about $0.03 per 1,000 pages, once per page |
| Chat, `gpt-6-luna` (part B) | $0.12 in, $0.60 out | about $0.001 per question |
| Vectors in Azure SQL | free offer | about 250 MB per 10,000 pages, of 32 GB |

The estimates assume about 1,100 tokens per page and 4,000 tokens in and 500 out per question. Measured in step 2: Polish text has about 2.5 characters per token, so 1,100 tokens are about 2,800 characters of page text. Step 6 measures the question.

Cheaper chat models exist, but they retire soon: `gpt-5-nano` ($0.055 in, $0.44 out) on 2027-02-09 and `gpt-4.1-nano` ($0.11 in, $0.44 out) on 2027-04-14. The first would save about $0.35 per 1,000 questions. `gpt-5.4-nano` costs more than `gpt-6-luna`. Step 6 checks the prices again.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Where text is processed | EU data zone | The model has no Poland-only deployment. The global type may process text outside the EU and saves only $0.002 per 1M tokens. |
| Order | Search by meaning, then answers | Answers are only as good as the retrieval under them. |
| Search modes | Separate switch, exact words by default | Merging would break "all words must appear" (SRCH-4) and the match counts. |
| Where embedding runs | Existing worker, database-driven loop | One path for new, old and failed pages. A queue and `Worker.Ai` can follow in Stage 2 or 3 if volume needs them. |
| Chat model (part B) | `gpt-6-luna`, confirmed at step 6 | Cheapest general-purpose model found that is not about to retire, with an EU data zone in Poland Central and quota on the subscription; retires 2028-03-11. Cheaper ones are about to retire (see Cost). |
| Libraries | `OpenAI` package only | Two calls do not need an agent framework. |

## Checked on 2026-12-22

- `Subscription 1` has unused EU data zone quota in Poland Central: 1,000K tokens per minute for `text-embedding-3-small` and 100K for `gpt-6-luna`. The `Microsoft.CognitiveServices` provider is registered.
- `text-embedding-3-small` [retires on 2028-02-09][retirement]. Changing the model means embedding everything again, which the indexer does by itself.
- EF Core 10 supports the `vector` type and [`VECTOR_DISTANCE`][ef]. It loads vector columns with their entity, so search queries must select only the columns they need.

## Risks

| Risk | Mitigation |
|---|---|
| Weak results for Polish or for poor OCR text | Step 2 measures it before anything is stored; `text-embedding-3-large` is the fallback, at $0.143 per 1M tokens and with a Poland-only deployment available. |
| The worker sleeps before old documents are embedded | The loop resumes at the next upload. |
| Exact search uses the free database allowance | Measured in step 3; shorter vectors or a vector index are the next options. |
| Document text leaves the database | It goes only to the project's own Azure OpenAI account, over Entra authentication, processed in the EU. |

## Not in this plan

The chat with stored history came afterwards: ADR 0019 and ADR 0020.

Chat history, streaming answers, field extraction and AI classification, Cosmos DB, Redis, Azure AI Search, a vector index.

## Progress

| Step | Status |
|---|---|
| 1. Azure OpenAI resource | done (2026-12-22) |
| 2. Embedding adapter and quality check | done; right passage in the top 5 for 29 of 30 questions, first for 26 (2026-12-22) |
| 3. Store embeddings | done; exact search over 30,000 vectors takes 54–100 ms on a GitHub runner (2026-12-22) |
| 4. Search API | done (2026-12-22) |
| 5. Search in the panel | done and deployed; a real question is still to be tried (2026-12-22) |
| 6. Questions API | done; quality check: 24 to 25 of 30 answered from the right page depending on the run, none invented; 3 of the rest have no answer in the passage (2026-12-22) |
| 7. Ask in the panel and acceptance | deployed (2026-12-22); the owner still has to try it |

[vectors]: https://learn.microsoft.com/sql/sql-server/ai/vectors?view=sql-server-ver17#vector-search
[vector-index]: https://learn.microsoft.com/sql/t-sql/statements/create-vector-index-transact-sql?view=sql-server-ver17
[embeddings]: https://learn.microsoft.com/azure/foundry/openai/how-to/embeddings#best-practices
[retirement]: https://learn.microsoft.com/azure/foundry/openai/concepts/model-retirement-schedule
[ef]: https://learn.microsoft.com/ef/core/providers/sql-server/vector-search
