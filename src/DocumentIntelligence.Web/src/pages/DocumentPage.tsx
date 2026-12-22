import { useEffect, useId, useMemo, useRef } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { useCategories, useDocument, useDocumentHits, useDocumentText, useUpdateDocument } from '../api/queries';
import type { DocumentStatus, PageMatches } from '../api/types';
import { useAuth } from '../auth/auth';
import { BusyBar, StatusStamp } from '../components/StatusStamp';
import { useToast } from '../components/toast';
import { useUpload } from '../components/upload';
import { useDocumentActions } from '../components/useDocumentActions';
import { confidenceLabel, formatDateTime, formatLabel, formatSize, plural } from '../lib/format';
import { segments } from '../lib/highlight';

/**
 * One document on its own page (DET-1–DET-5): metadata, category, failure advice and text per page.
 * The list's filters stay in the URL, so "All documents" goes back to the same list.
 */
export function DocumentPage() {
  const id = useParams().id!;
  const [params] = useSearchParams();
  const highlight = params.get('hl') ?? '';
  const startPage = Number(params.get('at'));
  const navigate = useNavigate();
  const listUrl = (() => {
    const next = new URLSearchParams(params);
    next.delete('hl');
    next.delete('at');
    const s = next.toString();
    return s ? `/?${s}` : '/';
  })();
  const onDeleted = () => navigate(listUrl);
  const auth = useAuth();
  const toast = useToast();
  const openUpload = useUpload();
  const actions = useDocumentActions();
  const categories = useCategories();
  const update = useUpdateDocument();
  const doc = useDocument(id);
  const status = doc.data?.status as DocumentStatus | undefined;
  const text = useDocumentText(id, status);
  const hits = useDocumentHits(id, highlight, status);
  const firstHit = useRef<HTMLElement | null>(null);
  const startPageRef = useRef<HTMLDivElement>(null);
  const heading = useRef<HTMLHeadingElement>(null);
  const categoryId = useId();

  const matchesByPage = useMemo(() => {
    const map = new Map<number, PageMatches['matches']>();
    for (const page of hits.data?.pages ?? []) map.set(page.page, page.matches);
    return map;
  }, [hits.data]);

  // The list may have been scrolled down. Runs before the effect below, which then moves to the hit.
  useEffect(() => {
    document.documentElement.scrollTop = 0;
  }, [id]);

  // Bring the first hit into view once text and offsets are in (DET-5).
  useEffect(() => {
    if (text.data && hits.data) {
      firstHit.current?.scrollIntoView({ block: 'center' });
    }
  }, [text.data, hits.data]);

  // A result found by meaning has no words to highlight: open at its page.
  useEffect(() => {
    if (text.data) {
      startPageRef.current?.scrollIntoView({ block: 'start' });
    }
  }, [text.data, startPage]);

  const loaded = !!doc.data;
  useEffect(() => {
    if (loaded) heading.current?.focus({ preventScroll: true });
  }, [id, loaded]);

  if (doc.isPending) {
    return <PageFrame listUrl={listUrl}>Loading the document…</PageFrame>;
  }
  if (doc.isError || !doc.data) {
    return (
      <PageFrame listUrl={listUrl}>
        <p className="text-sm text-muted">This document is not available. It may have been deleted.</p>
      </PageFrame>
    );
  }

  const d = doc.data;
  const totalHits = hits.data?.pages.reduce((n, p) => n + p.matchCount, 0) ?? 0;
  const by = d.uploadedBy === auth.user?.id ? 'you' : d.uploadedBy;
  let hitRefSet = false;

  async function changeCategory(value: string) {
    try {
      await update.mutateAsync({ id, categoryId: value });
      toast({ message: 'Category changed.' });
    } catch {
      toast({ message: 'The category could not be changed. Try again.', kind: 'error' });
    }
  }

  return (
    <PageFrame listUrl={listUrl}>
      <header className="flex flex-col gap-2">
        <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3">
          <h1
            ref={heading}
            tabIndex={-1}
            className="min-w-0 flex-[1_1_320px] text-[28px] leading-tight font-semibold tracking-[-0.01em] break-words outline-none"
          >
            {d.title}
          </h1>
          <div className="flex flex-wrap gap-2">
            <button type="button" onClick={() => actions.download(id, d.originalFileName)} className="btn">
              Download original
            </button>
            {d.status !== 'Failed' && (
              <>
                <button type="button" onClick={() => actions.reprocess(id, d.title)} className="btn">
                  Process again
                </button>
                <button type="button" onClick={() => actions.remove(id, d.title, onDeleted)} className="btn-danger">
                  Delete
                </button>
              </>
            )}
          </div>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <StatusStamp status={d.status} />
          <span className="text-[13px] text-muted">{formatDateTime(d.uploadedAt)}</span>
        </div>
        {(d.status === 'Processing' || d.status === 'Queued') && (
          <div className="flex items-center gap-2 text-[13px] text-muted">
            {d.status === 'Processing' && <BusyBar />}
            {d.status === 'Queued' ? 'Waiting to be processed…' : 'Extracting text…'}
          </div>
        )}
        <p className="font-mono text-xs leading-relaxed text-muted">
          {formatLabel(d.contentType, d.originalFileName)} · {formatSize(d.sizeBytes)} ·{' '}
          {d.pageCount > 0 ? plural(d.pageCount, 'page') : 'pages –'} · uploaded by {by}
          <br />
          file: {d.originalFileName}
          {d.tags.length > 0 && (
            <>
              <br />
              tags: {d.tags.join(', ')}
            </>
          )}
        </p>
      </header>

      {d.status === 'Failed' && (
        <div className="flex flex-col gap-3 rounded-[10px] border border-danger-line bg-danger-soft p-3.5">
          <div className="flex flex-col gap-1">
            <span className="text-sm font-semibold text-danger-strong">Text could not be extracted</span>
            <span className="text-sm leading-normal text-danger-text">
              {d.failure?.message ?? 'Processing failed.'} {d.failure?.advice}
            </span>
          </div>
          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              onClick={() =>
                openUpload({
                  title: d.title,
                  categoryId: d.category?.source === 'user' ? d.category.id : undefined,
                })
              }
              className="btn-primary h-10 rounded-lg px-4 text-sm"
            >
              Upload a sharper scan
            </button>
            <button type="button" onClick={() => actions.reprocess(id, d.title)} className="btn">
              Try again
            </button>
            <button type="button" onClick={() => actions.remove(id, d.title, onDeleted)} className="btn-danger">
              Delete
            </button>
          </div>
        </div>
      )}

      {d.status !== 'Failed' && (
        <div className="card flex flex-wrap items-center gap-x-4 gap-y-2 px-4 py-3">
          <div className="flex flex-wrap items-center gap-2.5">
            <label htmlFor={categoryId} className="text-[13px] text-ink-2">
              Category
            </label>
            <select
              id={categoryId}
              value={d.category?.id ?? ''}
              disabled={update.isPending}
              onChange={(e) => e.target.value && changeCategory(e.target.value)}
              className="h-9 rounded-lg border border-line-strong bg-white px-2 text-sm text-ink"
            >
              {!d.category && <option value="">Not sorted yet</option>}
              {categories.data?.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </div>
          {d.category?.source === 'user' && <span className="font-mono text-xs text-muted">set by you</span>}
          {d.category && d.category.source !== 'user' && (
            <>
              <span className="text-[13px] font-semibold text-ink-2">
                Recognized as <span className="text-ink">{d.category.name}</span>
              </span>
              <span className="font-mono text-xs text-muted">{confidenceLabel(d.category.confidence)}</span>
              <span className="text-xs text-muted">Change it if the guess is wrong.</span>
            </>
          )}
        </div>
      )}

      {d.status === 'Completed' && (
        <section className="flex flex-col gap-3" aria-label="Extracted text">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="text-lg font-semibold">Extracted text</h2>
            {highlight && hits.data && (
              <span className="font-mono text-xs text-muted">
                {totalHits > 0
                  ? `${plural(totalHits, 'match', 'matches')} for “${highlight}”`
                  : `no matches for “${highlight}”`}
              </span>
            )}
          </div>
          {text.isPending && <p className="text-sm text-muted">Loading text…</p>}
          {text.isError && <p className="text-sm text-danger">The text could not be loaded.</p>}
          {text.data?.length === 0 && <p className="text-sm text-muted">No text was found in this document.</p>}
          {text.data?.map((page) => (
            <div
              key={page.page}
              ref={page.page === startPage ? startPageRef : undefined}
              className="flex flex-col gap-1.5"
            >
              <span className="font-mono text-xs text-muted">page {page.page}</span>
              <div className="sheet" lang={d.language === 'auto' ? undefined : d.language}>
                {segments(page.text, matchesByPage.get(page.page) ?? []).map((part, i) => {
                  if (!part.hit) return <span key={i}>{part.text}</span>;
                  const first = !hitRefSet;
                  hitRefSet = true;
                  return (
                    <mark key={i} ref={first ? (el) => void (firstHit.current = el) : undefined}>
                      {part.text}
                    </mark>
                  );
                })}
              </div>
            </div>
          ))}
        </section>
      )}
    </PageFrame>
  );
}

function PageFrame({ children, listUrl }: { children: React.ReactNode; listUrl: string }) {
  return (
    <article aria-label="Document details" className="flex min-w-0 flex-col gap-5">
      <Link to={listUrl} className="btn self-start no-underline">
        <span aria-hidden="true">←</span> All documents
      </Link>
      {children}
    </article>
  );
}
