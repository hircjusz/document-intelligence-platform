import { useId, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { isBusy, useCategories, useDocumentList } from '../api/queries';
import type { DocumentListItem, DocumentSort, ListParams, SortDirection, StatusFilter } from '../api/types';
import { Chips } from '../components/Chips';
import { DocumentAddIcon } from '../components/icons';
import { BusyBar, StatusStamp } from '../components/StatusStamp';
import { useUpload } from '../components/upload';
import { useDocumentActions } from '../components/useDocumentActions';
import { formatDateTime } from '../lib/format';
import { DocumentDetailsPanel } from './DocumentDetailsPanel';

export const PAGE_SIZE = 25;
const STATUSES: StatusFilter[] = ['all', 'completed', 'processing', 'failed'];

function readParams(params: URLSearchParams): ListParams {
  const status = params.get('status') as StatusFilter | null;
  const sort = params.get('sort') === 'title' ? 'title' : 'uploadedAt';
  const dir = params.get('dir');
  return {
    status: status && STATUSES.includes(status) ? status : 'all',
    categoryId: params.get('category') || undefined,
    sort,
    direction: dir === 'asc' || dir === 'desc' ? dir : sort === 'title' ? 'asc' : 'desc',
    page: Math.max(1, Number(params.get('page')) || 1),
    pageSize: PAGE_SIZE,
  };
}

/** Documents list (DOC-1–DOC-10) with the details panel beside it, or full-screen on phones. */
export function DocumentsPage() {
  const { id } = useParams();
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const openUpload = useUpload();
  const actions = useDocumentActions();
  const query = readParams(params);
  const list = useDocumentList(query);
  const categories = useCategories();
  const [menuId, setMenuId] = useState<string | null>(null);
  const statusId = useId();
  const highlight = params.get('hl') ?? '';

  function setParam(changes: Record<string, string | undefined>) {
    const next = new URLSearchParams(params);
    for (const [k, v] of Object.entries(changes)) {
      if (v) next.set(k, v);
      else next.delete(k);
    }
    if (!('page' in changes)) next.delete('page');
    setParams(next, { replace: true });
  }

  function sortBy(sort: DocumentSort) {
    const direction: SortDirection =
      query.sort === sort ? (query.direction === 'asc' ? 'desc' : 'asc') : sort === 'title' ? 'asc' : 'desc';
    setParam({ sort, dir: direction });
  }

  const keep = (() => {
    const next = new URLSearchParams(params);
    next.delete('hl');
    const s = next.toString();
    return s ? `?${s}` : '';
  })();
  const openDoc = (docId: string) => navigate(`/documents/${docId}${keep}`);
  const closeDoc = () => navigate(`/${keep}`);

  const data = list.data;
  const counts = data?.counts;
  const empty = data && counts?.status.all === 0;

  const chips = [
    { id: '', name: 'All', count: counts?.status.all },
    ...(counts?.categories ?? [])
      .filter((c) => c.categoryId)
      .map((c) => ({ id: c.categoryId!, name: c.name ?? '', count: c.count })),
  ];

  const ariaSort = (sort: DocumentSort) =>
    query.sort === sort ? (query.direction === 'asc' ? 'ascending' : 'descending') : 'none';
  const arrow = (sort: DocumentSort) => (query.sort === sort ? (query.direction === 'asc' ? '↑' : '↓') : '');

  const first = data && data.total > 0 ? (data.page - 1) * data.pageSize + 1 : 0;
  const last = data ? Math.min(data.total, data.page * data.pageSize) : 0;
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;
  const categoryName = (d: DocumentListItem) =>
    d.category?.name ?? (isBusy(d.status) ? 'Detecting…' : d.status === 'Failed' ? '–' : 'Not sorted');

  return (
    <div className="flex flex-col gap-4">
      <div className={`flex flex-col gap-1 ${id ? 'max-md:hidden' : ''}`}>
        <h1 className="text-[28px] font-semibold tracking-[-0.01em]">Documents</h1>
        <p className="text-[15px] text-muted">
          PDF, PNG, JPG or TIFF. Drop files anywhere on this page. Text is extracted and indexed automatically.
        </p>
      </div>

      {list.isError && !data && (
        <div role="alert" className="card p-5 text-sm text-danger-text">
          The documents could not be loaded.{' '}
          <button type="button" onClick={() => list.refetch()} className="text-accent underline">
            Try again
          </button>
        </div>
      )}
      {list.isPending && <p className="text-sm text-muted">Loading documents…</p>}

      {empty && (
        <div className="flex flex-col items-center gap-3 rounded-[14px] border-2 border-dashed border-line-strong bg-white px-6 py-12 text-center">
          <DocumentAddIcon size={32} className="text-accent" />
          <h2 className="text-lg font-semibold">No documents yet</h2>
          <p className="max-w-[420px] text-[15px] leading-normal text-muted">
            Upload an invoice, contract or scan. In a few seconds you can read its text and search it.
          </p>
          <button type="button" onClick={() => openUpload()} className="btn-primary">
            Upload your first document
          </button>
        </div>
      )}

      <div className="flex flex-wrap items-start gap-6">
        {data && !empty && (
          <div className={`flex min-w-0 flex-[3_1_560px] flex-col gap-3 ${id ? 'max-md:hidden' : ''}`}>
            <Chips
              chips={chips}
              selected={query.categoryId ?? ''}
              onSelect={(c) => setParam({ category: c || undefined })}
            />
            <div className="flex flex-wrap items-center gap-2.5">
              <label htmlFor={statusId} className="text-sm font-medium text-ink-2">
                Status
              </label>
              <select
                id={statusId}
                value={query.status}
                onChange={(e) => setParam({ status: e.target.value === 'all' ? undefined : e.target.value })}
                className="h-10 rounded-lg border border-line-strong bg-white px-2.5 text-sm text-ink"
              >
                <option value="all">All ({counts?.status.all})</option>
                <option value="completed">Completed ({counts?.status.completed})</option>
                <option value="processing">Processing ({counts?.status.processing})</option>
                <option value="failed">Failed ({counts?.status.failed})</option>
              </select>
              <span className="text-[13px] text-muted" aria-live="polite">
                {data.total > 0 ? `Showing ${first}–${last} of ${data.total}` : 'No documents shown'}
              </span>
            </div>

            {data.items.length === 0 ? (
              <p className="card px-4 py-5 text-sm text-muted">
                No documents with this {query.status !== 'all' ? 'status' : 'category'}.{' '}
                <button
                  type="button"
                  onClick={() => setParam({ status: undefined, category: undefined })}
                  className="text-accent underline"
                >
                  Show all
                </button>
              </p>
            ) : (
              <>
                <div className="card overflow-x-auto max-md:hidden">
                  <table className="w-full border-collapse text-sm">
                    <thead>
                      <tr className="text-left text-xs tracking-[0.04em] text-muted uppercase">
                        <th aria-sort={ariaSort('title')} className="border-b border-line px-3 py-2">
                          <button
                            type="button"
                            onClick={() => sortBy('title')}
                            className="h-8 px-1 font-semibold uppercase"
                          >
                            Name {arrow('title')}
                          </button>
                        </th>
                        <th className="border-b border-line px-4 py-2 font-semibold">Type</th>
                        <th className="border-b border-line px-4 py-2 font-semibold">Status</th>
                        <th className="border-b border-line px-4 py-2 font-semibold">Pages</th>
                        <th aria-sort={ariaSort('uploadedAt')} className="border-b border-line px-3 py-2">
                          <button
                            type="button"
                            onClick={() => sortBy('uploadedAt')}
                            className="h-8 px-1 font-semibold uppercase"
                          >
                            Uploaded {arrow('uploadedAt')}
                          </button>
                        </th>
                        <th className="border-b border-line px-4 py-2">
                          <span className="sr-only">Actions</span>
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.items.map((d) => (
                        <DocumentRow
                          key={d.id}
                          doc={d}
                          selected={d.id === id}
                          menuOpen={menuId === d.id}
                          categoryName={categoryName(d)}
                          onOpen={() => openDoc(d.id)}
                          onToggleMenu={() => setMenuId(menuId === d.id ? null : d.id)}
                          onDownload={() => {
                            setMenuId(null);
                            void actions.download(d.id, d.title);
                          }}
                          onReprocess={() => {
                            setMenuId(null);
                            void actions.reprocess(d.id, d.title);
                          }}
                          onDelete={() => {
                            setMenuId(null);
                            void actions.remove(d.id, d.title, d.id === id ? closeDoc : undefined);
                          }}
                        />
                      ))}
                    </tbody>
                  </table>
                </div>

                <ul className="flex flex-col gap-2.5 md:hidden">
                  {data.items.map((d) => (
                    <li key={d.id}>
                      <Link
                        to={`/documents/${d.id}${keep}`}
                        className="flex min-h-11 flex-col items-start gap-2 rounded-xl border border-line bg-white px-4 py-3.5 no-underline"
                      >
                        <span className="text-[15px] font-semibold break-words text-accent">{d.title}</span>
                        <span className="flex flex-wrap items-center gap-2.5 text-[13px] text-muted">
                          <StatusStamp status={d.status} />
                          {categoryName(d)} · {formatDateTime(d.uploadedAt)}
                        </span>
                      </Link>
                    </li>
                  ))}
                </ul>
              </>
            )}

            {pages > 1 && (
              <nav aria-label="Pages" className="flex items-center gap-2">
                <button
                  type="button"
                  disabled={data.page <= 1}
                  onClick={() => setParam({ page: String(data.page - 1) })}
                  className="btn disabled:opacity-50"
                >
                  Previous
                </button>
                <span className="text-sm text-muted">
                  Page {data.page} of {pages}
                </span>
                <button
                  type="button"
                  disabled={data.page >= pages}
                  onClick={() => setParam({ page: String(data.page + 1) })}
                  className="btn disabled:opacity-50"
                >
                  Next
                </button>
              </nav>
            )}
          </div>
        )}
        {id && <DocumentDetailsPanel key={id} id={id} highlight={highlight} onClose={closeDoc} onDeleted={closeDoc} />}
      </div>
      {categories.isError && <span className="sr-only">Categories could not be loaded.</span>}
    </div>
  );
}

function DocumentRow({
  doc,
  selected,
  menuOpen,
  categoryName,
  onOpen,
  onToggleMenu,
  onDownload,
  onReprocess,
  onDelete,
}: {
  doc: DocumentListItem;
  selected: boolean;
  menuOpen: boolean;
  categoryName: string;
  onOpen: () => void;
  onToggleMenu: () => void;
  onDownload: () => void;
  onReprocess: () => void;
  onDelete: () => void;
}) {
  const cell = 'border-b border-paper-2 px-3 py-2.5 text-ink-2';
  return (
    <>
      <tr className={selected ? 'bg-accent-soft' : 'hover:bg-hover'} aria-selected={selected}>
        <td className="border-b border-paper-2 px-3 py-2.5">
          <button
            type="button"
            onClick={onOpen}
            title={doc.title}
            className="block max-w-[240px] truncate py-1.5 text-left text-sm font-semibold text-accent"
          >
            {doc.title}
          </button>
        </td>
        <td className={cell}>{categoryName}</td>
        <td className={cell}>
          <div className="flex flex-col items-start gap-1.5">
            <StatusStamp status={doc.status} />
            {doc.status === 'Processing' && <BusyBar />}
          </div>
        </td>
        <td className={cell}>{doc.status === 'Completed' ? doc.pageCount : '–'}</td>
        <td className={cell}>{formatDateTime(doc.uploadedAt)}</td>
        <td className="border-b border-paper-2 px-3 py-1.5 text-right">
          <button
            type="button"
            onClick={onToggleMenu}
            aria-expanded={menuOpen}
            aria-label={`Actions for ${doc.title}`}
            className="h-10 w-10 rounded-lg text-lg leading-none text-ink-2 hover:bg-paper-2"
          >
            ⋯
          </button>
        </td>
      </tr>
      {menuOpen && (
        <tr className="bg-paper">
          <td colSpan={6} className="border-b border-line px-4 py-2.5">
            <div className="flex flex-wrap gap-2">
              <button type="button" onClick={onOpen} className="btn h-9">
                Open
              </button>
              <button type="button" onClick={onDownload} className="btn h-9">
                Download original
              </button>
              <button type="button" onClick={onReprocess} className="btn h-9">
                Process again
              </button>
              <button type="button" onClick={onDelete} className="btn-danger h-9">
                Delete
              </button>
            </div>
          </td>
        </tr>
      )}
    </>
  );
}
