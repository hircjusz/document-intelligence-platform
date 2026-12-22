import { Link } from 'react-router';
import type { Answer, AnswerSource } from '../../api/types';

/** An answer with the pages it is based on (SRCH-8), or the note that the documents do not hold one. */
export function AnswerView({ answer }: { answer: Answer }) {
  if (answer.answer === null) {
    return (
      <div className="card p-4 text-sm leading-relaxed text-ink-2">
        <p className="font-semibold text-ink">Not found in your documents.</p>
        <p>
          Try other words or a more specific question. New documents can be asked about a little after their text is
          extracted.
        </p>
      </div>
    );
  }

  return (
    <section aria-label="Answer" className="flex flex-col gap-4">
      <div className="card flex flex-col gap-2 p-4">
        <p className="text-[15px] leading-relaxed whitespace-pre-wrap text-ink">{answer.answer}</p>
        <p className="text-xs text-muted">Written by AI and can be wrong. Check it against the pages below.</p>
      </div>
      <h2 className="text-base font-semibold">Sources</h2>
      <ol className="flex flex-col gap-3">
        {answer.sources.map((source) => (
          <SourceCard key={`${source.documentId}-${source.page}`} source={source} />
        ))}
      </ol>
    </section>
  );
}

function SourceCard({ source }: { source: AnswerSource }) {
  return (
    <li className="flex flex-col gap-2 rounded-xl border border-line bg-white px-[18px] py-4">
      <div className="flex flex-wrap justify-between gap-3">
        <Link
          to={`/documents/${source.documentId}?at=${source.page}`}
          className="py-1 text-[15px] font-semibold no-underline"
        >
          {source.title}
        </Link>
        <span className="font-mono text-xs text-muted">page {source.page}</span>
      </div>
      <p className="text-sm leading-relaxed text-ink-2">
        {source.excerpt.truncatedStart && '… '}
        {source.excerpt.text}
        {source.excerpt.truncatedEnd && ' …'}
      </p>
    </li>
  );
}
