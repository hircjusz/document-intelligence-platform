import { useEffect, useId, useRef, useState, type DragEvent, type KeyboardEvent } from 'react';
import { useApi } from '../api/ApiContext';
import { useCategories, useInvalidateDocuments } from '../api/queries';
import type { DocumentLanguage } from '../api/types';
import { ACCEPT, checkFile, parseList, problemText, titleFromFileName, type FileProblem } from '../lib/files';
import { formatSize, plural } from '../lib/format';
import { useToast } from './toast';
import type { UploadRequest } from './upload';

interface Staged {
  key: string;
  file: File;
  title: string;
  categoryId: string; // '' = detect automatically
  problem: FileProblem | null;
}

let nextKey = 1;

function stage(files: File[], title?: string, categoryId?: string): Staged[] {
  return files.map((file) => ({
    key: `f${nextKey++}`,
    file,
    title: title && files.length === 1 ? title : titleFromFileName(file.name),
    categoryId: categoryId ?? '',
    problem: checkFile(file),
  }));
}

const UPLOAD_CONCURRENCY = 3;

/** Upload dialog (UPL-1–UPL-6): several files, a title and category per file, shared tags and language. */
export function UploadDialog({ request, onClose }: { request: UploadRequest; onClose: () => void }) {
  const api = useApi();
  const toast = useToast();
  const invalidate = useInvalidateDocuments();
  const categories = useCategories();
  const [files, setFiles] = useState<Staged[]>(() => stage(request.files ?? [], request.title, request.categoryId));
  const [tags, setTags] = useState('');
  const [language, setLanguage] = useState<DocumentLanguage>('auto');
  const [sending, setSending] = useState(false);
  const dialog = useRef<HTMLDivElement>(null);
  const titleId = useId();

  const valid = files.filter((f) => !f.problem);
  const missingTitle = valid.some((f) => !f.title.trim());
  const canConfirm = valid.length > 0 && !missingTitle && !sending;

  // Focus inside the dialog, Esc closes, Tab stays inside (NFR-UX keyboard use).
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    dialog.current?.querySelector<HTMLElement>('input, select, button')?.focus();
    return () => previous?.focus();
  }, []);

  function onKeyDown(e: KeyboardEvent) {
    if (e.key === 'Escape' && !sending) {
      e.stopPropagation();
      onClose();
    }
    if (e.key === 'Tab' && dialog.current) {
      const focusable = Array.from(
        dialog.current.querySelectorAll<HTMLElement>('input, select, button, [href]'),
      ).filter((el) => !el.hasAttribute('disabled'));
      const first = focusable[0];
      const last = focusable[focusable.length - 1];
      if (e.shiftKey && document.activeElement === first) {
        e.preventDefault();
        last?.focus();
      } else if (!e.shiftKey && document.activeElement === last) {
        e.preventDefault();
        first?.focus();
      }
    }
  }

  function add(list: FileList | File[] | null | undefined) {
    if (list && list.length > 0) {
      setFiles((current) => [...current, ...stage(Array.from(list))]);
    }
  }

  function update(key: string, change: Partial<Staged>) {
    setFiles((current) => current.map((f) => (f.key === key ? { ...f, ...change } : f)));
  }

  async function confirm() {
    if (!canConfirm) return;
    setSending(true);
    const tagList = parseList(tags);
    const queue = [...valid];
    let uploaded = 0;
    const failed: string[] = [];

    async function worker() {
      for (let item = queue.shift(); item; item = queue.shift()) {
        try {
          await api.upload(
            {
              file: item.file,
              title: item.title.trim(),
              categoryId: item.categoryId || undefined,
              tags: tagList,
              language,
            },
            crypto.randomUUID(),
          );
          uploaded += 1;
        } catch {
          failed.push(item.file.name);
        }
      }
    }

    await Promise.all(Array.from({ length: Math.min(UPLOAD_CONCURRENCY, queue.length) }, worker));
    await invalidate();
    setSending(false);

    const skipped = files.length - valid.length;
    const parts = [];
    if (uploaded > 0) parts.push(`${plural(uploaded, 'file')} uploaded. Extracting text…`);
    if (failed.length > 0) parts.push(`${plural(failed.length, 'file')} could not be uploaded: ${failed.join(', ')}.`);
    if (skipped > 0) parts.push(`${plural(skipped, 'file')} ${skipped === 1 ? 'was' : 'were'} skipped.`);
    toast({ message: parts.join(' '), kind: uploaded === 0 ? 'error' : 'info' });

    if (failed.length === 0) {
      onClose();
    } else {
      setFiles((current) => current.filter((f) => failed.includes(f.file.name)));
    }
  }

  const stopDrag = (e: DragEvent) => {
    e.preventDefault();
    e.stopPropagation();
  };

  const heading = files.length ? `Upload ${plural(files.length, 'file')}` : 'Upload documents';
  const confirmLabel = sending ? 'Uploading…' : `Upload ${plural(valid.length, 'file')}`;

  return (
    <div
      className="fixed inset-0 z-40 flex items-start justify-center overflow-auto bg-ink/45 px-4 py-12 max-md:py-4"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && !sending) onClose();
      }}
      onDragEnter={stopDrag}
      onDragOver={stopDrag}
      onDrop={(e) => {
        stopDrag(e);
        add(e.dataTransfer.files);
      }}
    >
      <div
        ref={dialog}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        onKeyDown={onKeyDown}
        className="flex w-full max-w-[760px] flex-col gap-[18px] rounded-[14px] border border-line-side bg-sheet p-6 max-md:p-4"
      >
        <div className="flex flex-col gap-1">
          <h2 id={titleId} className="text-xl font-semibold">
            {heading}
          </h2>
          <p className="text-sm leading-normal text-muted">
            Add files, give each one a title and choose the category it goes to. Leave the category on automatic to let
            the platform decide.
          </p>
        </div>

        <label
          className={`relative flex cursor-pointer flex-col items-center justify-center gap-1 rounded-[10px] border-2 border-dashed border-line-strong bg-paper p-3.5 text-center focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-accent ${
            files.length ? 'min-h-16' : 'min-h-40'
          }`}
        >
          <span className="text-[15px] font-semibold text-accent">Drop files here or choose them</span>
          <span className="font-mono text-xs text-muted">PDF, PNG, JPG, TIFF · max 50 MB per file</span>
          <input
            type="file"
            multiple
            accept={ACCEPT}
            aria-label="Choose files to upload"
            onChange={(e) => {
              add(e.target.files);
              e.target.value = '';
            }}
            className="absolute inset-0 h-full w-full cursor-pointer opacity-0"
          />
        </label>

        {files.length > 0 && (
          <ul className="flex flex-col overflow-hidden rounded-[10px] border border-line bg-white">
            {files.map((f) => (
              <li
                key={f.key}
                className="flex flex-wrap items-end gap-x-4 gap-y-2.5 border-b border-paper-2 px-3.5 py-3 last:border-b-0"
              >
                <div className="flex min-w-0 flex-[1_1_260px] flex-col gap-1">
                  {!f.problem && (
                    <label className="flex flex-col gap-1 text-xs font-semibold text-ink-2">
                      Title
                      <input
                        value={f.title}
                        maxLength={200}
                        required
                        aria-invalid={!f.title.trim()}
                        onChange={(e) => update(f.key, { title: e.target.value })}
                        placeholder="Document title"
                        className={`h-[38px] rounded-lg border bg-white px-2.5 text-[15px] font-medium text-ink ${
                          f.title.trim() ? 'border-line-strong' : 'border-danger'
                        }`}
                      />
                    </label>
                  )}
                  <span className={`font-mono text-xs break-all ${f.problem ? 'text-danger' : 'text-muted'}`}>
                    {f.file.name} · {formatSize(f.file.size)}
                    {f.problem && ` · ${problemText(f.problem)}`}
                  </span>
                </div>
                {!f.problem && (
                  <label className="flex flex-col gap-1 text-xs font-semibold text-ink-2">
                    Category
                    <select
                      value={f.categoryId}
                      onChange={(e) => update(f.key, { categoryId: e.target.value })}
                      className="h-[38px] rounded-lg border border-line-strong bg-white px-2 text-sm font-normal text-ink"
                    >
                      <option value="">Detect automatically</option>
                      {categories.data?.map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.name}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                <button
                  type="button"
                  disabled={sending}
                  onClick={() => setFiles((current) => current.filter((x) => x.key !== f.key))}
                  aria-label={`Remove ${f.file.name} from upload`}
                  className="h-9 w-9 rounded-lg border border-line bg-white text-base leading-none text-ink-2"
                >
                  ×
                </button>
              </li>
            ))}
          </ul>
        )}

        <div className="flex flex-wrap gap-3">
          <div className="flex flex-[1_1_240px] flex-col gap-1.5">
            <label htmlFor={`${titleId}-tags`} className="label">
              Tags <span className="font-normal text-muted">(optional, comma separated)</span>
            </label>
            <input
              id={`${titleId}-tags`}
              value={tags}
              onChange={(e) => setTags(e.target.value)}
              placeholder="e.g. client Kowalski, 2026"
              className="field"
            />
          </div>
          <div className="flex flex-[1_1_240px] flex-col gap-1.5">
            <label htmlFor={`${titleId}-lang`} className="label">
              Document language
            </label>
            <select
              id={`${titleId}-lang`}
              value={language}
              onChange={(e) => setLanguage(e.target.value as DocumentLanguage)}
              className="field px-2.5"
            >
              <option value="auto">Detect automatically</option>
              <option value="pl">Polish</option>
              <option value="en">English</option>
            </select>
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-end gap-2.5">
          {missingTitle && <span className="mr-auto text-sm text-danger">Every file needs a title.</span>}
          <button
            type="button"
            disabled={sending}
            onClick={onClose}
            className="btn h-11 rounded-[10px] px-[18px] text-[15px]"
          >
            Cancel
          </button>
          <button type="button" disabled={!canConfirm} onClick={confirm} className="btn-primary">
            {confirmLabel}
          </button>
        </div>
      </div>
    </div>
  );
}
