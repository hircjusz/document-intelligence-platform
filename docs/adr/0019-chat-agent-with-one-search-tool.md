# 0019. Chat agent with one search tool

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

The panel gets a chat (SRCH-9) in which a question can build on the ones before it, such as "and when do they return it?". The fixed pipeline of `POST /api/questions` (ADR 0018) searches with the words of the question, so a follow-up finds nothing useful. Something has to turn it into a search, and sometimes search twice. The owner also wants to see Microsoft Agent Framework at work.

## Decision

- **Microsoft Agent Framework** (`Microsoft.Agents.AI.OpenAI`), one `ChatClientAgent` behind the `IChatAgent` port in Infrastructure. The model, account and sign-in are those of ADR 0018.
- **One tool, `search_documents(query)`**, which only reads: the same merged search by meaning and by words over Azure SQL as in ADR 0018. The model chooses only the words. The document a chat is limited to is fixed in code, so no instruction hidden in a document can widen it.
- **Grounding stays in code** (`ChatService`): at most 3 searches per question, passages are numbered, and a cited number that was not sent is dropped. An answer without a valid source counts as not found.
- **The Responses API with `store: false`**: `gpt-6-luna` refuses tools together with a reasoning effort in Chat Completions. The service keeps no copy of a chat; the platform sends the last 6 turns itself.
- `POST /api/questions` and the Ask page stay as they are. Both share the limit of 60 questions per user and hour.

## Alternatives considered

| Option | Why not |
|---|---|
| Rewrite the follow-up with one model call, then the pipeline of ADR 0018 | Works without a framework, but always costs two calls and searches once. |
| Azure AI Search agentic retrieval | A second search service with a monthly price, next to vectors that already work in Azure SQL. |
| Agent hosted in Microsoft Foundry | Chats and tools would live in another service. |
| Agent Framework 1.29 | Needs the version 11 `Microsoft.Extensions` packages; 1.28 fits .NET 10. |

## Consequences

- A question takes at least two model calls (choose the search, then answer) and up to four.
- This replaces "the model gets no tools" of ADR 0018 for the chat only. The worst case is still a wrong answer: the tool cannot write, call out or reach another document than allowed.
- The content filter can block a question, as in ADR 0018.
- The adapter for the Responses API is marked experimental, so an upgrade of the package can need code changes. They stay in one file.
- `PolishChatTests` checks follow-ups, a missing answer and hidden instructions against the real model.
