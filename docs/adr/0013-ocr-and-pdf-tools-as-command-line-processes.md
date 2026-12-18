# 0013. Tesseract and Poppler as command-line tools in the worker image

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

ADR 0008 makes Tesseract the default OCR engine behind `ITextExtractor` and leaves to a spike at the start of the OCR worker task (Stage 1 task 5) how .NET calls it, and which libraries read a PDF's text layer and render scanned pages to images. The worker runs as a Linux container (Ubuntu 24.04 based .NET 10 images) on Container Apps, scales to zero, and handles one document at a time.

Options checked (December 2026):

| Need | Option | Findings |
|---|---|---|
| OCR | `Tesseract` NuGet (charlesw) | Last release 5.2.0 in November 2022. Bundles Windows native libraries only; on Linux it needs `libtesseract`/`libleptonica` with the exact file names it probes, usually fixed with symlinks. |
| OCR | `TesseractOCR` NuGet (fork, 5.5.x) | Active. Bundles glibc `linux-x64` Tesseract 5.5.5 and Leptonica 1.87.0 from conda-forge, but not their dependencies (C++ runtime, libarchive, curl, image codecs): those must come from a conda-forge environment with `LD_LIBRARY_PATH` set. |
| OCR | `tesseract` CLI from Ubuntu packages | `tesseract-ocr` 5.3.4 with `tesseract-ocr-pol` and `-eng` data; apt resolves every dependency. Reads PNG, JPEG and multi-page TIFF, and a list file of images; `tsv` output gives every word with a confidence. |
| PDF text layer | `pdftotext` (Poppler) | One call returns all pages separated by form feeds, with Polish letters intact. `pdfinfo` gives the page count and reports password-protected files. |
| PDF text layer | PdfPig (managed, Apache 2.0) | Works, but is still 0.1.x, and a second PDF library is not needed once Poppler is in the image for rendering. |
| PDF rendering | `pdftoppm` (Poppler) | Renders one page at a chosen DPI to a grayscale PNG. |
| PDF rendering | PDFium wrappers (PDFtoImage, Docnet) | More native libraries (PDFium, SkiaSharp) to ship and keep in step. |

The spike ran the CLI path on generated fixtures: a text PDF keeps every Polish diacritic through `pdftotext`; a 300 DPI scan is recognized with an average word confidence around 0.95; a heavily blurred scan yields no words, and a moderately blurred one stays readable at about 0.8.

## Decision

- The worker image installs `tesseract-ocr`, `tesseract-ocr-pol`, `tesseract-ocr-eng` and `poppler-utils` from the Ubuntu archive. The text extractor in `Infrastructure` (`CommandLineTextExtractor`) runs them as child processes: `pdfinfo` (page count, encryption), `pdftotext` (text layer of all pages), `pdftoppm -r 300 -gray` (pages without a usable text layer, in batches) and `tesseract … tsv` (OCR with word confidences).
- A PDF page whose text layer has fewer than 30 letters and digits is treated as a scan and goes through OCR; a mixed PDF gets both kinds of pages.
- Processes get their arguments as an argument list (never a shell), run on a temporary copy of the file in a folder that is deleted afterwards, and are killed (with their children) when the processing timeout or shutdown cancels them. `OMP_THREAD_LIMIT=1` keeps Tesseract to one thread.
- Tool paths, render DPI, the text-layer threshold, the page limit and the OCR batch size are configuration (`TextExtraction:*`), so the extractor also runs on a developer machine with the tools installed.
- No OCR or PDF NuGet package is used in production code. Tests use PdfPig only to write PDF fixtures.

## Alternatives considered

| Option | Why not |
|---|---|
| `Tesseract` NuGet wrapper | Unmaintained since 2022 and Windows-first; Linux needs hand-made symlinks to system libraries. |
| `TesseractOCR` NuGet fork | Native code inside the worker process (a crash or leak takes the worker down) and a conda-forge environment in the image just to satisfy its dependencies. |
| PdfPig for the text layer, PDFium for rendering | Two more libraries for what Poppler, already needed, does in one package. |
| Azure Document Intelligence only | Rejected in ADR 0008 (F0 page limits, S0 cost). |

## Consequences

- One process start per tool call (a handful per document) costs milliseconds against seconds of OCR per page.
- A crash, hang or memory leak in Tesseract or Poppler stays in the child process; the worker sees an exit code or a timeout and retries or fails the document.
- Upgrading Tesseract or Poppler means changing the base image or the package pins in `infrastructure/docker/worker-ocr/Dockerfile`; the language data comes from Ubuntu's `tessdata` packages (the "fast" models). Switching to the more accurate `tessdata_best` models is a configuration of the image, not of the code.
- The image grows by roughly 100 MB; it is pulled only when the worker scales up from zero.
- The integration tests that run the extractor need the tools on the machine; CI installs them on the local-stack runner.
