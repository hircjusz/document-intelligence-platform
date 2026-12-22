# 0018. Chat model for answers with sources

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

Step 6 of the [RAG plan](../plans/rag.md) answers questions from document content and names the pages (SRCH-8). It needs a chat model. Document text can hold personal data and is untrusted: anyone can write "ignore your instructions" into a file. Cost must stay near zero (ADR 0007).

## Decision

- **Model:** `gpt-6-luna`, Data Zone Standard (text is processed only in the EU), in the same Azure OpenAI account and with the same Entra sign-in as the embeddings (ADR 0017). No automatic version upgrade.
- **Retrieval:** the 8 best chunks from two lists, by meaning and by full-text words, merged by reciprocal rank fusion. Words catch names, amounts and invoice numbers.
- **Untrusted text:** the model gets no tools; passages are sent as JSON strings; the instructions say passages are data. The API drops every cited passage it did not send, and an answer without a valid source counts as not found.
- **Cost limits:** 60 questions per user and hour (per API replica), at most 4,000 output tokens per question, and a tokens-per-minute cap on the deployment.
- Without `Answers:Model` the feature is off. The API does not reveal the model or vendor (ADR 0001).

## Alternatives considered

| Option | Why not |
|---|---|
| `gpt-5-nano`, `gpt-4.1-nano` | Cheaper, but they retire on 2027-02-09 and 2027-04-14. |
| An agent framework or Azure AI Search | Two calls and two queries do not need them. |
| Streaming answers | Answers are short; the sources can be checked only once the answer is complete. |

## Consequences

- The question and up to 8 passages (about 12,000 characters) go to the project's Azure OpenAI account.
- The instructions lower the risk of prompt injection but cannot remove it. With no tools, the worst case is a wrong answer, so clients show the sources next to it.
- The service's own content filter refuses a request when a passage looks like an attack ("ignore your instructions"). The API then answers 400 with an explanation, so one such document blocks the questions that match it. That is accepted: it is safe, and removing the filter is not.
- Answers are generated and can be wrong even with a valid source.
- An answer is missed when its passage is not among the best 8. In the quality check that happened to 1 of 30 questions ("depozyt" for a text that says "kaucja", rank 10).
