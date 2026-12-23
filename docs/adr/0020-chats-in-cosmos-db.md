# 0020. Chats in Azure Cosmos DB

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

Chats (SRCH-9) must survive closing the browser. A chat is one small document, always read by its owner and ID, and should disappear by itself. Azure SQL (ADR 0003) could hold it, but every read would wake the paused free database, and the owner wants to use Cosmos DB, which is also an AI-200 topic.

## Decision

- **Azure Cosmos DB for NoSQL, free tier**: 1,000 RU/s and 25 GB at no cost, one account per subscription. The account's total throughput is capped at 1,000 RU/s, so it cannot exceed the free allowance.
- **One item per chat, partitioned by `/userId`**. Every call names the signed-in user's partition, so another user's chat is not found. A new question is appended with a patch.
- **Chats are deleted 30 days after their last question** (container TTL).
- `/turns/*` is not indexed: nothing searches inside chats.
- **Entra sign-in only** (ADR 0012). The API's identity gets the Cosmos DB data contributor role on this one container. Locally the emulator uses a connection string.
- A small store of our own (`CosmosChatStore`) on the `Microsoft.Azure.Cosmos` SDK.

## Alternatives considered

| Option | Why not |
|---|---|
| `Microsoft.Agents.AI.CosmosNoSql`, the framework's own chat history | Preview only, stores all passages the tool returned, and has no list of chats. |
| Azure SQL | See Context. Still the fallback if the free tier ever goes away. |
| Serverless Cosmos DB | Not covered by the free tier. |

## Consequences

- The free tier is chosen when the account is created and used up for this subscription. Recreating the account keeps it only once the old one is deleted.
- A chat keeps short excerpts from its source pages. They stay up to 30 days after the document itself is deleted.
- A chat holds at most 50 questions, far below the 2 MB item limit.
- There is no way yet to delete a chat by hand.
