# 0008. OCR engine behind an interface: Tesseract first, Azure Document Intelligence second

- **Status:** Accepted
- **Date:** 2026-12-17

## Context

Stage 1 needs text from PDFs and images (PNG, JPG, TIFF) in Polish and English. Options differ in cost, quality and limits:

- **Tesseract** (open source) runs inside the worker container, costs nothing per page, supports Polish (`pol`) and English (`eng`), and has no page or size limits. Quality on poor scans is lower; it needs PDF pages rasterised to images first.
- **Azure Document Intelligence** (Read/Layout models) gives better quality and layout, but the free **F0** tier processes only the **first two pages** of a PDF/TIFF, accepts files up to **4 MB**, and allows 500 pages a month. S0 removes these limits but is paid per page.
- Many PDFs already have a text layer; extracting it directly is faster and more accurate than OCR.

Clients must never depend on the engine (ADR 0001).

## Decision

- `Application` defines a port, `ITextExtractor` (or `IOcrEngine`), returning engine-neutral results: text per page, page count, a confidence value, and a neutral failure reason (for example `Unreadable`, `UnsupportedFormat`, `Encrypted`, `TooLarge`).
- The worker pipeline:
  1. If the file is a PDF with a usable text layer, extract the text directly (no OCR).
  2. Otherwise rasterise pages and run the configured OCR engine.
- **Tesseract is the default engine** in Stage 1 (`pol+eng`, or the language chosen at upload).
- **Azure Document Intelligence** is the second adapter, selected by configuration. On F0 it is used only where its limits fit (small documents, experiments); a document over the F0 limits is not silently truncated: the adapter either falls back to Tesseract or fails with `TooLarge`.
- Engine-specific code lives only in `Infrastructure`. Responses and stored data carry no engine names.

## Alternatives considered

| Option | Why not |
|---|---|
| Azure Document Intelligence only | F0 silently drops pages after the second; S0 costs per page from day one. |
| Tesseract only, no abstraction | Locks the platform to one engine; Stage 3 needs richer extraction. |
| Third-party OCR SaaS | Cost, data leaving Azure, no AI-200 value. |

## Consequences

- The worker image contains Tesseract and language data (`pol`, `eng`) and a PDF rasteriser; image size grows, which is fine for a scale-to-zero worker.
- A spike at the start of the worker task picks the .NET bindings (a NuGet wrapper vs calling the `tesseract` CLI) and the PDF libraries; the choice is recorded in the plan, or in an ADR if it is not obvious.
- Comparing both engines on the same documents becomes a cheap experiment.
