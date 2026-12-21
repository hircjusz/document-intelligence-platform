import type { DocumentStatus } from '../api/types';

const COLORS: Record<DocumentStatus, string> = {
  Queued: 'border-muted text-muted',
  Processing: 'border-busy text-busy',
  Completed: 'border-accent text-accent',
  Failed: 'border-danger text-danger',
};

/** Stamp-style status badge: always text, never colour alone (DOC-1). */
export function StatusStamp({ status }: { status: string }) {
  const colors = COLORS[status as DocumentStatus] ?? COLORS.Queued;
  return (
    <span
      className={`inline-block rounded border-[1.5px] bg-white px-2 py-0.5 font-mono text-[11px] font-semibold tracking-[0.06em] uppercase ${colors}`}
    >
      {status}
    </span>
  );
}

/** Indeterminate bar while a document is processing: the API reports no percentage, so none is faked. */
export function BusyBar() {
  return (
    <div aria-hidden="true" className="h-1 w-24 overflow-hidden rounded-sm bg-busy-soft">
      <div className="busy-bar h-full w-2/5 bg-busy" />
    </div>
  );
}
