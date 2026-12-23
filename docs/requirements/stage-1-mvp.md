# Stage 1 requirements: Document Processing MVP

**Stage goal:** a signed-in user uploads a PDF in the panel and can search for any phrase in its content.

**Sources:** CLAUDE.md, the accepted panel mockup (claude.ai artifact `RcX6inLK5kQVBSMNyzGyXy`; source in the project's `mockups/panel/` folder: Login, Main, Search, Phone, Categories, Upload), and the Impeccable critique in `.impeccable/critique/`. Critique findings are referenced as `F1`...`F24`.

**Priorities:** **Must** is required for Stage 1 to be done. **Should** is in Stage 1 unless it threatens the stage goal. **Later** names the stage that delivers it.

## 1. Users and scope

- In Stage 1 the only client is the platform's own web panel. The CRM and other clients are future work (ADR 0001).
- One shared workspace. Every allowed user sees all documents and categories in it. Each document records who uploaded it.
- Roles, multiple workspaces, sharing and per-user document visibility are out of scope.

## 2. Domain vocabulary

| Term | Meaning |
|---|---|
| Document | One uploaded file plus its metadata (title, category, tags, language), status and extracted text. |
| Page | One page of a document. Extracted text is stored per page so search can say where a hit is. |
| Category | A user-defined bucket (for example Invoices, Contracts). Has a name and optional keywords that help automatic classification. Exactly one category per completed document. |
| Status | `Queued` → `Processing` → `Completed` or `Failed`. |
| Failure reason | An engine-neutral code plus a plain-language message and advice (for example `Unreadable`: "The scan is too blurry to read. Upload a sharper scan (at least 300 DPI) or a PDF with a text layer."). |

## 3. Sign-in and access (Login screen)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| AUTH-1 | Must | Users sign in with a Microsoft account through Entra ID (MSAL). Work/school and personal Microsoft accounts are accepted (ADR 0006). | Given a user on the allowlist, when they choose "Sign in with Microsoft" and complete sign-in, then they land on the documents list. |
| AUTH-2 | Must | Only allowlisted users get access. A signed-in user who is not allowed sees the "Sign-in failed. Your account doesn't have access to this workspace yet…" state, with options to sign in with another account. | The API returns `403` for a valid token of a non-allowlisted user; the panel shows the access-denied state, not a blank page. |
| AUTH-3 | Must | Every API endpoint except a health probe requires a valid bearer token (issuer, audience, scope checked). | Calls without a token get `401`; with a token for another audience get `401`. |
| AUTH-4 | Should | Login screen shows "Can't sign in? Get help" (link to a help page) and "No account yet? Create a free account" (Microsoft account sign-up). (F4) | Both links present and working. |
| AUTH-5 | Must | Sign out from the sidebar or phone top bar clears the MSAL session and returns to the login screen. | After sign-out, the browser back button does not show documents. |

## 4. Documents list (Main screen)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| DOC-1 | Must | Table of documents with columns Name (title), Type (category), Status, Pages, Uploaded, Actions. | Columns as listed; status uses the stamp-style badge with text, never colour alone (F19). |
| DOC-2 | Must | Sort by Name and by Uploaded, ascending/descending, with `aria-sort` on headers. Default: newest first. (F1) | Clicking a header toggles direction; the arrow and `aria-sort` reflect it. |
| DOC-3 | Must | Status filter chips: All (with count), Completed, Processing (includes Queued), Failed. (F1) | Choosing Failed shows only failed documents; an empty filtered result says "No documents with this status. Show all". |
| DOC-4 | Must | Category chips with counts filter the list by category. | Choosing a category shows only its documents; counts match the API. |
| DOC-5 | Must | Row menu: Open, Download original, Process again, Delete. (F1) | Each action calls the corresponding API endpoint (section 8). |
| DOC-6 | Must | Processing documents show progress; the list updates without a manual refresh while any document is Queued or Processing. | A document uploaded in the panel moves to Completed on screen without reload (polling of the status endpoint is acceptable in Stage 1). |
| DOC-7 | Must | Empty state when there are no documents: "No documents yet", short explanation, "Upload your first document". No fake "Queued" status. (F6) | With an empty database, the empty state is shown. |
| DOC-8 | Must | Delete offers Undo in a toast for about 8 seconds (F5). The API soft-deletes; Undo restores. | After Delete then Undo, the document is back with its text and search hits. Soft-deleted documents never appear in lists or search. |
| DOC-9 | Should | Pagination (or incremental loading) and a shown/total counter for long lists. (F21) | With 100+ documents the page stays responsive and the count is correct. |
| DOC-10 | Should | Drop files anywhere on the page to start an upload; a "Drop to upload: PDF, PNG, JPG or TIFF" overlay appears while dragging. (F9) | Dragging a file over the page shows the overlay; dropping opens the upload dialog with the files staged. |

## 5. Document details

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| DET-1 | Must | Selecting a document opens it on its own page, with "← All documents" back to the same list and filters. It shows: title, status, uploaded date, format, size, page count, uploaded by, original file name, tags. Internal IDs are not shown. (F17) | All fields present for a completed document. |
| DET-2 | Must | Extracted text per page, with the page number. | A 3-page PDF shows text for pages 1–3. |
| DET-3 | Must | Category: "Recognized as <category>" with a confidence label when it was detected automatically, or "set by you" when chosen at upload. The user can change it ("Change it if the guess is wrong."). | Changing the category updates the list, counts and search filter. |
| DET-4 | Must | Failed documents show what happened and advice, with actions "Upload a sharper scan" (primary), "Try again" and "Delete". (F13) | A failed document shows its failure reason message; no engine names appear. |
| DET-5 | Must | Opening a document from a search result highlights the matched phrase and scrolls to it. (F15) | The first hit is highlighted with `mark` and visible without scrolling. |
| DET-6 | Later (Stage 3) | Extracted fields (invoice number, seller, payment terms and so on) as shown in the mockup. In Stage 1 the section is hidden. (F16) | Not shown in Stage 1. |

## 6. Upload (Upload dialog)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| UPL-1 | Must | Upload several files at once (dialog file picker with `multiple`, or drop). Each file is staged as a row. (F2) | Dropping 20 files stages 20 rows; confirming creates 20 documents. |
| UPL-2 | Must | Each staged file has a **Title** (required; prefilled from the file name with `_`/`-` replaced by spaces) and a **Category** (default "Detect automatically", or any existing category). | Confirm is disabled while a valid file has an empty title. |
| UPL-3 | Must | Shared optional **Tags** (free text) and **Document language** (Detect automatically, Polish, English) for the batch. | Values are sent with each file and shown in details. |
| UPL-4 | Must | Client-side validation: allowed types PDF, PNG, JPG/JPEG, TIFF; max **50 MB per file**. Invalid files stay in the list marked with the reason ("not supported: use PDF, PNG, JPG or TIFF", "too large: max 50 MB") and are skipped on confirm. (F7) | A `.zip` and a 60 MB PDF are flagged and not uploaded; the toast says how many were skipped. |
| UPL-5 | Must | The API enforces the same rules regardless of the client (type checked by content signature, not only extension; size limit). | Uploading a renamed `.exe` as `.pdf` via the API returns `415`/`400` with a neutral error. |
| UPL-6 | Must | After confirm, a toast reports the result ("3 files uploaded. Extracting text… 1 file was skipped.") and new documents appear as Queued. | As described. |
| UPL-7 | Must | Upload and processing are asynchronous: `POST /api/documents` returns `202` with `{ documentId, status: "Queued" }` as soon as the file is stored and the processing message is sent. | Response under 2 s for a 10 MB file on a local stack (excluding network transfer). |

## 7. Processing (OCR worker)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| PRC-1 | Must | For each uploaded document the worker extracts text per page: PDFs with a usable text layer are read directly; scanned PDFs and images go through OCR (ADR 0008). | A text PDF and a scanned PDF of the same content both become searchable. |
| PRC-2 | Must | Status moves Queued → Processing → Completed or Failed, and is visible through the status endpoint. | Integration test observes all transitions. |
| PRC-3 | Must | OCR language follows the upload choice; "Detect automatically" uses Polish + English together. | Polish diacritics are preserved in extracted text. |
| PRC-4 | Must | Unreadable or unsupported content ends as Failed with an engine-neutral reason and advice (see vocabulary). Low OCR confidence below a configurable threshold counts as unreadable. | A deliberately blurred scan ends as Failed with `Unreadable`. |
| PRC-5 | Must | Processing is idempotent: the same message delivered twice does not duplicate pages or corrupt status (at-least-once delivery). | Test re-delivers a message; page count stays correct. |
| PRC-6 | Must | Transient failures are retried; after the retry limit the document is Failed with reason `ProcessingError` and the message is not lost silently (dead-lettered or logged). | Simulated storage outage recovers within retries. |
| PRC-7 | Must | "Process again" re-runs processing for a document and replaces its pages and category guess (unless the category was set by the user). | Re-processing a completed document leaves exactly one set of pages. |
| PRC-8 | Must | Automatic categorisation in Stage 1 is keyword-based: the category whose keywords best match the extracted text wins, with a confidence score; no match → "Other". User-chosen categories are never overwritten. AI classification replaces the scorer in Stage 3 behind the same port. | A document containing "faktura" and "NIP" lands in Invoices when those are its keywords. |

## 8. Search (Search screen)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| SRCH-1 | Must | Global search bar in the header and on phone; full-text search across all **Completed** documents. Typing or Enter switches to results; focus alone does not change the view (F8). `×` and Esc clear the search (F11). | As described; keyboard-only users can search and return. |
| SRCH-2 | Must | Each result shows document title, category, **page number of the hit** and **number of matches**, with a snippet and the matched phrase highlighted. (F14) | A phrase on page 3 of a PDF shows "page 3". |
| SRCH-3 | Must | Search is case- and diacritic-insensitive for Polish: "platnosci" finds "płatności", "zolw" finds "żółw". | Integration test with these exact pairs passes against SQL Server full-text (ADR 0003 records the fallback if `ł` is not folded). |
| SRCH-4 | Must | Phrase search: a multi-word query in quotes matches the phrase; otherwise all words must appear. | "termin płatności" with quotes matches only that phrase. |
| SRCH-5 | Must | Category filter chips narrow the results. | Results respect the selected category. |
| SRCH-6 | Must | Zero results: suggest a shorter phrase, explain that processing or failed documents are not searchable yet, link to document statuses. (F6) | As described. |
| SRCH-7 | Must | **Stage acceptance:** a newly uploaded PDF's phrase is findable within 60 s of the document reaching Completed. | End-to-end test on the deployed stack. |
| SRCH-8 | Later (Stage 3) | Semantic and vector search, question answering with cited pages. | Not in Stage 1; search by meaning and questions with cited pages are in the API and the panel, see `docs/plans/rag.md`. |
| SRCH-9 | Later (Stage 3) | Chat about the documents, opened from every page of the panel: follow-up questions, answers with links to the pages, on a document's page only from that document. Chats are private and deleted 30 days after the last question. | Not in Stage 1; ADR 0019 and ADR 0020. |

## 9. Categories (Categories screen)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| CAT-1 | Must | List categories with name, keywords and document count; "Show documents" jumps to the filtered list. | Counts match the documents list. |
| CAT-2 | Must | Add a category: name (required, unique, case-insensitive) and optional comma-separated keywords. Errors shown inline. | Duplicate name shows the error and nothing is saved. |
| CAT-3 | Must | Edit name and keywords; remove a category. Documents of a removed category move to "Other". | After removal, counts move to Other. |
| CAT-4 | Must | A built-in "Other" category always exists and cannot be removed. Seed set on first run: Invoices, Contracts, Court filings, HR documents, Other (keywords as in the mockup). | Fresh database contains the seed set. |
| CAT-5 | Should | Changing keywords does not re-classify existing documents automatically; "Process again" does. | As described. |

## 10. Phone layout (Phone screen)

| ID | Priority | Requirement | Acceptance criteria |
|---|---|---|---|
| MOB-1 | Must | Below ~760 px: top bar instead of sidebar, cards instead of the table, document details adapted to the narrow screen. (F3) | At 390 × 844 no horizontal scrolling; search and Upload reachable without scrolling. |

## 11. Public API (Stage 1, v1)

Engine-neutral, JSON, bearer-token protected. Breaking changes go to `/api/v2` (ADR 0001). Errors use RFC 9457 problem details.

| Method and path | Purpose | Notes |
|---|---|---|
| `POST /api/documents` | Upload one file | `multipart/form-data`: `file` (required), `title` (required), `categoryId` (optional; absent = detect automatically), `tags` (optional, repeated), `language` (`auto` \| `pl` \| `en`, default `auto`). Optional `Idempotency-Key` header. Returns `202 { "documentId", "status": "Queued" }`. |
| `GET /api/documents` | List | Query: `status`, `categoryId`, `sort` (`title` \| `uploadedAt`), `direction`, `page`, `pageSize`. Returns items + total + counts per status and category. |
| `GET /api/documents/{id}` | Details | Metadata, category with `source` (`auto` \| `user`) and confidence, failure reason if any. |
| `GET /api/documents/{id}/status` | Status only | Cheap, for polling. |
| `GET /api/documents/{id}/text` | Extracted text | Per page: `[{ "page": 1, "text": "..." }]`. |
| `GET /api/documents/{id}/search?q=` | Hits inside one document | Pages and offsets, for highlighting. |
| `GET /api/documents/{id}/content` | Download original | Streams the original file with its content type. |
| `PATCH /api/documents/{id}` | Edit metadata | `title`, `categoryId`, `tags`. |
| `POST /api/documents/{id}/reprocess` | Process again | `202`. |
| `DELETE /api/documents/{id}` | Soft delete | `204`. |
| `POST /api/documents/{id}/restore` | Undo delete | `200`. |
| `GET /api/search?q=&categoryId=&page=` | Global search | Results with title, category, page, match count, snippet with match offsets. |
| `GET/POST /api/categories`, `PUT/DELETE /api/categories/{id}` | Manage categories | `Other` cannot be deleted. |
| `GET /api/documents/{id}/analysis` | Reserved | Returns `404`/`501` until Stage 3. |
| `GET /healthz` | Health probe | Anonymous; no dependency details. |

## 12. Out of scope for Stage 1

- CRM integration and client-credentials clients (planned; the auth model already allows it).
- Webhooks for processing completion.
- Extracted fields, AI classification, summaries, semantic search, RAG (Stage 3).
- Event Grid, Functions, topics/subscriptions (Stage 2).
- Bulk actions with checkboxes, keyboard shortcuts beyond `/` and Esc (F21), help centre (F18).

## 13. Open questions

| # | Question | Default until answered |
|---|---|---|
| Q1 | UI language: English only, or Polish too? (F22) | English UI, document text marked with its `lang`; dates in one format. |
| Q2 | Should the access allowlist be managed in the panel, or is configuration enough? | Configuration only. |
| Q3 | Should "Detect automatically" for language try to detect, or always use Polish + English? | Polish + English together. |
