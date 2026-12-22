import { Link, useSearchParams } from 'react-router';
import { useFeatures, useSearch } from '../api/queries';
import type { SearchMode, SearchResult } from '../api/types';
import { Chips } from '../components/Chips';
import { plural } from '../lib/format';
import { highlightTerm, segments } from '../lib/highlight';

const modes = [
  { id: 'exact', name: 'Exact words' },
  { id: 'meaning', name: 'By meaning' },
];

/** Search results (SRCH-1, SRCH-2, SRCH-5, SRCH-6, SRCH-8). The query comes from the header bar. */
export function SearchPage() {
  const [params, setParams] = useSearchParams();
  const q = params.get('q') ?? '';
  const categoryId = params.get('category') || undefined;
  const mode: SearchMode = params.get('mode') === 'meaning' ? 'meaning' : 'exact';
  const byMeaning = mode === 'meaning';
  const features = useFeatures();
  const search = useSearch(q, mode, categoryId);
  const data = search.data;
  const total = data?.categoryCounts.reduce((n, c) => n + c.count, 0);

  const chips = [
    { id: '', name: 'All', count: total },
    ...(data?.categoryCounts ?? [])
      .filter((c) => c.categoryId)
      .map((c) => ({ id: c.categoryId!, name: c.name ?? '', count: c.count })),
  ];

  function setParam(name: string, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(name, value);
    else next.delete(name);
    setParams(next, { replace: true });
  }

  const label = !q.trim()
    ? byMeaning
      ? 'Type a question in the search bar above and press Enter.'
      : 'Type a phrase in the search bar above.'
    : search.isError
      ? ''
      : !data
        ? 'Searching…'
        : byMeaning && data.total > 0
          ? `Closest documents for “${data.query}”`
          : `${plural(data.total, 'result')} for “${data.query}”`;

  return (
    <div className="flex max-w-[880px] flex-col gap-4">
      <div className="flex flex-col gap-1">
        <h1 className="text-[28px] font-semibold tracking-[-0.01em]">Search</h1>
        <p className="text-[15px] text-muted">
          {byMeaning
            ? 'Finds passages with a similar meaning, even when the document uses other words. Ask in your own words and press Enter.'
            : 'Full-text search across all processed documents. Polish characters are optional: “platnosci” finds “płatności”. Put a phrase in quotes to find it exactly.'}
        </p>
      </div>
      {(features.data?.searchByMeaning || byMeaning) && (
        <Chips
          chips={modes}
          selected={mode}
          onSelect={(id) => setParam('mode', id === 'meaning' ? id : '')}
          label="How to search"
        />
      )}
      {data && chips.length > 1 && (
        <Chips chips={chips} selected={categoryId ?? ''} onSelect={(id) => setParam('category', id)} />
      )}
      <span className="text-sm text-muted" aria-live="polite">
        {label}
      </span>

      {search.isError && (
        <div role="alert" className="card p-4 text-sm text-danger-text">
          {byMeaning
            ? 'Search by meaning is not available right now. Try again later or switch to exact words.'
            : 'The search did not work. Try a different phrase or try again.'}
        </div>
      )}

      {data && data.total === 0 && (
        <div className="rounded-xl border border-line bg-white px-[18px] py-4 text-sm leading-relaxed text-ink-2">
          {byMeaning
            ? 'No documents are ready for search by meaning yet. A document is ready a little after its text is extracted.'
            : 'Try a shorter phrase or a single word. Documents that are still processing or failed are not searchable yet.'}{' '}
          <Link to="/?status=processing" className="underline">
            Check document statuses
          </Link>
        </div>
      )}

      <ol className="flex flex-col gap-3">
        {data?.items.map((r) => (
          <ResultCard key={`${r.documentId}-${r.page}`} result={r} q={q} byMeaning={byMeaning} />
        ))}
      </ol>
    </div>
  );
}

function ResultCard({ result, q, byMeaning }: { result: SearchResult; q: string; byMeaning: boolean }) {
  const target = byMeaning ? `at=${result.page}` : `hl=${encodeURIComponent(highlightTerm(q))}`;
  const otherPages = result.pages.filter((p) => p.page !== result.page);
  return (
    <li className="flex flex-col gap-2 rounded-xl border border-line bg-white px-[18px] py-4">
      <div className="flex flex-wrap justify-between gap-3">
        <Link to={`/documents/${result.documentId}?${target}`} className="py-1 text-[15px] font-semibold no-underline">
          {result.title}
        </Link>
        <span className="font-mono text-xs text-muted">
          {result.category?.name ?? 'Not sorted'} · page {result.page}
          {!byMeaning && ` · ${plural(result.matchCount, 'match', 'matches')}`}
        </span>
      </div>
      <p className="text-sm leading-relaxed text-ink-2">
        {result.snippet.truncatedStart && '… '}
        {segments(result.snippet.text, result.snippet.highlights).map((part, i) =>
          part.hit ? <mark key={i}>{part.text}</mark> : <span key={i}>{part.text}</span>,
        )}
        {result.snippet.truncatedEnd && ' …'}
      </p>
      {otherPages.length > 0 && (
        <span className="font-mono text-xs text-muted">
          also on {otherPages.length === 1 ? 'page' : 'pages'} {otherPages.map((p) => p.page).join(', ')}
        </span>
      )}
    </li>
  );
}
