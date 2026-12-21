import type { TextSpan } from '../api/types';

export interface Segment {
  text: string;
  hit: boolean;
}

/** Splits text into plain and highlighted parts by match offsets (overlaps and out-of-range spans are dropped). */
export function segments(text: string, spans: readonly TextSpan[]): Segment[] {
  const sorted = [...spans].filter((s) => s.length > 0 && s.start >= 0).sort((a, b) => a.start - b.start);
  const parts: Segment[] = [];
  let at = 0;
  for (const span of sorted) {
    if (span.start < at || span.start >= text.length) {
      continue;
    }
    const end = Math.min(text.length, span.start + span.length);
    if (span.start > at) {
      parts.push({ text: text.slice(at, span.start), hit: false });
    }
    parts.push({ text: text.slice(span.start, end), hit: true });
    at = end;
  }
  if (at < text.length) {
    parts.push({ text: text.slice(at), hit: false });
  }
  return parts;
}

/** The phrase to highlight in a document opened from search: the query without quotes. */
export function highlightTerm(q: string): string {
  return q.replace(/"/g, '').trim();
}
