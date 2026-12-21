import { useMutation } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { useApi } from '../api/ApiContext';
import { ApiError } from '../api/client';
import { useCategories, useInvalidateDocuments } from '../api/queries';
import type { Category, CategoryRequest } from '../api/types';
import { useToast } from '../components/toast';
import { parseList } from '../lib/files';
import { plural } from '../lib/format';

function errorsOf(error: unknown): { name?: string; keywords?: string; other?: string } {
  if (error instanceof ApiError) {
    const fields = error.fieldErrors();
    const name = fields['name'];
    const keywords = Object.entries(fields).find(([k]) => k.startsWith('keywords'))?.[1];
    if (name || keywords) return { name, keywords };
    return { other: error.message };
  }
  return { other: 'Saving did not work. Try again.' };
}

/** Categories screen (CAT-1–CAT-3). */
export function CategoriesPage() {
  const categories = useCategories();
  const navigate = useNavigate();
  const [editing, setEditing] = useState<string | null>(null);

  return (
    <div className="flex max-w-[880px] flex-col gap-5">
      <div className="flex flex-col gap-1">
        <h1 className="text-[28px] font-semibold tracking-[-0.01em]">Categories</h1>
        <p className="text-[15px] leading-normal text-muted">
          Every uploaded document is sorted into one category automatically. Use categories to narrow search and the
          document list. Keywords help the classifier recognize your own document types. Changed keywords apply to
          documents processed from now on; use “Process again” on older ones.
        </p>
      </div>

      {categories.isPending && <p className="text-sm text-muted">Loading categories…</p>}
      {categories.isError && (
        <p role="alert" className="text-sm text-danger">
          The categories could not be loaded.
        </p>
      )}

      {categories.data && (
        <ul className="card overflow-hidden">
          {categories.data.map((c) =>
            editing === c.id ? (
              <li key={c.id} className="border-b border-paper-2 px-5 py-4 last:border-b-0">
                <CategoryForm category={c} onDone={() => setEditing(null)} />
              </li>
            ) : (
              <CategoryRow
                key={c.id}
                category={c}
                onEdit={() => setEditing(c.id)}
                onShow={() => navigate(`/?category=${c.id}`)}
              />
            ),
          )}
        </ul>
      )}

      <div className="card p-5">
        <CategoryForm />
      </div>
    </div>
  );
}

function CategoryRow({ category: c, onEdit, onShow }: { category: Category; onEdit: () => void; onShow: () => void }) {
  const api = useApi();
  const toast = useToast();
  const invalidate = useInvalidateDocuments();
  const [confirming, setConfirming] = useState(false);
  const remove = useMutation({
    mutationFn: () => api.deleteCategory(c.id),
    onSuccess: async () => {
      await invalidate();
      toast({ message: `“${c.name}” removed. Its documents moved to Other.` });
    },
    onError: () => toast({ message: `“${c.name}” could not be removed.`, kind: 'error' }),
  });

  return (
    <li className="flex flex-wrap items-center gap-x-5 gap-y-3 border-b border-paper-2 px-5 py-4 last:border-b-0">
      <div className="flex min-w-0 flex-[1_1_220px] flex-col gap-1">
        <span className="text-[15px] font-semibold text-ink">
          {c.name}
          {c.isBuiltIn && <span className="ml-2 font-mono text-xs font-normal text-muted">built in</span>}
        </span>
        <span className="font-mono text-xs break-words text-muted">
          {c.keywords.length ? c.keywords.join(', ') : 'no keywords'}
        </span>
      </div>
      <span className="font-mono text-[13px] text-ink-2">{plural(c.documentCount, 'document')}</span>
      <div className="flex flex-wrap gap-2">
        <button type="button" onClick={onShow} className="btn h-9">
          Show documents
        </button>
        <button type="button" onClick={onEdit} className="btn h-9" aria-label={`Edit ${c.name}`}>
          Edit
        </button>
        {!c.isBuiltIn &&
          (confirming ? (
            <>
              <button
                type="button"
                disabled={remove.isPending}
                onClick={() => remove.mutate()}
                className="btn-danger h-9"
              >
                Remove {c.name}?
              </button>
              <button type="button" onClick={() => setConfirming(false)} className="btn h-9">
                Keep
              </button>
            </>
          ) : (
            <button
              type="button"
              onClick={() => setConfirming(true)}
              className="btn-danger h-9"
              aria-label={`Remove ${c.name}`}
            >
              Remove
            </button>
          ))}
      </div>
    </li>
  );
}

/** Add form, or edit form when a category is given. Errors from the API are shown inline (CAT-2). */
function CategoryForm({ category, onDone }: { category?: Category; onDone?: () => void }) {
  const api = useApi();
  const toast = useToast();
  const invalidate = useInvalidateDocuments();
  const id = useId();
  const [name, setName] = useState(category?.name ?? '');
  const [keywords, setKeywords] = useState(category?.keywords.join(', ') ?? '');
  const [errors, setErrors] = useState<ReturnType<typeof errorsOf>>({});

  const save = useMutation({
    mutationFn: (body: CategoryRequest) =>
      category ? api.updateCategory(category.id, body) : api.createCategory(body),
    onSuccess: async (saved) => {
      await invalidate();
      toast({ message: category ? `“${saved.name}” saved.` : `“${saved.name}” added.` });
      setErrors({});
      if (!category) {
        setName('');
        setKeywords('');
      }
      onDone?.();
    },
    onError: (error) => setErrors(errorsOf(error)),
  });

  function submit(e: FormEvent) {
    e.preventDefault();
    if (!name.trim()) {
      setErrors({ name: 'Enter a name.' });
      return;
    }
    save.mutate({ name: name.trim(), keywords: parseList(keywords) });
  }

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-3">
      {!category && <h2 className="text-[17px] font-semibold">Add a category</h2>}
      <div className="flex flex-wrap gap-3">
        <div className="flex flex-[1_1_220px] flex-col gap-1.5">
          <label htmlFor={`${id}-name`} className="label">
            Name
          </label>
          <input
            id={`${id}-name`}
            value={name}
            maxLength={100}
            onChange={(e) => setName(e.target.value)}
            placeholder="e.g. Insurance policies"
            aria-invalid={!!errors.name}
            aria-describedby={errors.name ? `${id}-name-error` : undefined}
            className={`field ${errors.name ? 'border-danger' : ''}`}
          />
          {errors.name && (
            <span id={`${id}-name-error`} role="alert" className="text-[13px] text-danger">
              {errors.name}
            </span>
          )}
        </div>
        <div className="flex flex-[2_1_320px] flex-col gap-1.5">
          <label htmlFor={`${id}-keywords`} className="label">
            Keywords <span className="font-normal text-muted">(optional, comma separated)</span>
          </label>
          <input
            id={`${id}-keywords`}
            value={keywords}
            onChange={(e) => setKeywords(e.target.value)}
            placeholder="e.g. polisa, ubezpieczenie, OC"
            aria-invalid={!!errors.keywords}
            className={`field ${errors.keywords ? 'border-danger' : ''}`}
          />
          {errors.keywords && (
            <span role="alert" className="text-[13px] text-danger">
              {errors.keywords}
            </span>
          )}
        </div>
      </div>
      {errors.other && (
        <span role="alert" className="text-[13px] text-danger">
          {errors.other}
        </span>
      )}
      <div className="flex gap-2">
        <button type="submit" disabled={save.isPending} className="btn-primary h-[42px]">
          {category ? 'Save' : 'Add category'}
        </button>
        {category && (
          <button type="button" onClick={onDone} className="btn h-[42px]">
            Cancel
          </button>
        )}
      </div>
    </form>
  );
}
