# 0002. C# / .NET 10 only, modular monolith with two deployables

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

The platform needs an HTTP API and background processing (OCR, later AI and indexing). The owner works in .NET and is preparing for the Microsoft AI-200 exam, which is SDK-heavy on Azure. One language across API, workers and Functions keeps tooling, tests and shared code simple. AI-200 also expects basic Python, but mixing languages in this repo would double the build, test and container story for little product benefit.

Microservices from day one would add network calls, distributed failure modes and several pipelines before there is any load that needs them.

## Decision

- **Backend is C# / .NET 10 only.** ASP.NET Core for the API, .NET Worker Services for background processing, Azure Functions (.NET isolated worker) where serverless fits (Stage 2). No Python in this repository; Python for AI-200 is learned separately.
- **Modular monolith in code**, with clean layering:
  - `Domain`: entities, value objects, domain events; references nothing.
  - `Application`: use cases and ports (interfaces), references `Domain`.
  - `Infrastructure`: adapters (Azure SQL, Blob, Service Bus, OCR engines, LLMs) implementing `Application` ports.
  - `Api` and workers: composition roots.
- **Two deployables in Stage 1:** `DocumentIntelligence.Api` and `DocumentIntelligence.Worker.Ocr`. Further components (AI worker, indexing worker, Functions) become separate deployables only when there is a reason: different scaling, different runtime needs or a stage that introduces them.
- Layer boundaries are enforced by architecture tests in `tests/ArchitectureTests`.

## Alternatives considered

| Option | Why not |
|---|---|
| Microservices per capability from the start | Operational cost and complexity without a scaling need. |
| Single process (API does OCR in-request) | OCR is slow and CPU-heavy; it would block requests and cannot scale independently or to zero. |
| Python workers for OCR/AI | Second toolchain and container story; the owner's goal is .NET on Azure. |

## Consequences

- One solution, one test runner, shared contracts between API and worker.
- The worker can scale to zero on queue length independently of the API (ADR 0004).
- Splitting later is cheap because modules already talk through `Application` ports and messages.
