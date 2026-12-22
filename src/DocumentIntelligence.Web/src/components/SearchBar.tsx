import { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router';
import { SearchIcon } from './icons';

const DEBOUNCE_MS = 300;

/**
 * Global search box (SRCH-1). Typing (debounced) or Enter opens the results; focus alone changes
 * nothing. Search by meaning runs on Enter only, because each search is a paid call. "×" and Esc
 * clear the search and go back to where the user was. "/" focuses it.
 */
export function SearchBar() {
  const navigate = useNavigate();
  const location = useLocation();
  const [params] = useSearchParams();
  const onSearch = location.pathname === '/search';
  const urlQuery = onSearch ? (params.get('q') ?? '') : '';
  const onEnterOnly = onSearch && params.get('mode') === 'meaning';
  const [text, setText] = useState(urlQuery);
  const input = useRef<HTMLInputElement>(null);
  const returnTo = useRef('/');

  const [seenUrlQuery, setSeenUrlQuery] = useState(urlQuery);

  // Follow the URL (back/forward, leaving search) unless the box already says the same.
  if (urlQuery !== seenUrlQuery) {
    setSeenUrlQuery(urlQuery);
    if (text.trim() !== urlQuery.trim()) {
      setText(urlQuery);
    }
  }

  useEffect(() => {
    if (!onSearch) {
      returnTo.current = location.pathname + location.search;
    }
  }, [onSearch, location.pathname, location.search]);

  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      const target = e.target as HTMLElement | null;
      const typing = target && (target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName));
      if (e.key === '/' && !typing && !e.ctrlKey && !e.metaKey && !e.altKey) {
        e.preventDefault();
        input.current?.focus();
      }
    }
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  function go(value: string) {
    const q = value.trim();
    if (!q) {
      return;
    }
    const next = new URLSearchParams(onSearch ? params : undefined);
    next.set('q', q);
    navigate({ pathname: '/search', search: next.toString() }, { replace: onSearch });
  }

  useEffect(() => {
    const q = text.trim();
    if (onEnterOnly || !q || q === urlQuery.trim()) {
      return;
    }
    const timer = window.setTimeout(() => go(text), DEBOUNCE_MS);
    return () => window.clearTimeout(timer);
    // go depends on the URL, which the effect must not chase while the user types
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [text, onEnterOnly]);

  function clear() {
    setText('');
    if (onSearch) {
      navigate(returnTo.current.startsWith('/search') ? '/' : returnTo.current);
    }
    input.current?.focus();
  }

  return (
    <div className="flex h-11 min-w-0 flex-[1_1_260px] items-center gap-2.5 rounded-[10px] border border-line-strong bg-white px-3.5 focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-accent">
      <SearchIcon className="shrink-0 text-faint" />
      <input
        ref={input}
        type="search"
        aria-label="Search text in all documents"
        placeholder="Search text in all documents"
        value={text}
        onChange={(e) => setText(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter') {
            e.preventDefault();
            go(text);
          } else if (e.key === 'Escape') {
            e.preventDefault();
            clear();
          }
        }}
        className="min-w-0 flex-1 bg-transparent text-[15px] text-ink outline-none [&::-webkit-search-cancel-button]:hidden"
      />
      {text && (
        <button
          type="button"
          onClick={clear}
          aria-label="Clear search"
          className="h-8 w-8 shrink-0 rounded-md bg-paper-2 text-base leading-none text-ink-2"
        >
          ×
        </button>
      )}
    </div>
  );
}
