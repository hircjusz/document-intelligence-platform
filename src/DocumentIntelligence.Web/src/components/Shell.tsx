import { useRef, useState, type DragEvent, type ReactNode } from 'react';
import { NavLink, useLocation } from 'react-router';
import { useFeatures } from '../api/queries';
import { initialsOf, useAuth } from '../auth/auth';
import { ChatDrawer } from './chat/ChatDrawer';
import { DocumentIcon, FolderIcon, LogoMark, QuestionIcon, UploadIcon } from './icons';
import { SearchBar } from './SearchBar';
import { useUpload } from './upload';

function hasFiles(e: DragEvent) {
  return Array.from(e.dataTransfer?.types ?? []).includes('Files');
}

/** App frame: sidebar on wide screens, top bar on phones (MOB-1), search and Upload above every page. */
export function Shell({ children }: { children: ReactNode }) {
  const auth = useAuth();
  const openUpload = useUpload();
  const location = useLocation();
  const { questions, chat } = useFeatures().data ?? {};
  const [dragging, setDragging] = useState(false);
  const depth = useRef(0);
  const user = auth.user!;
  const onDocuments = location.pathname === '/' || location.pathname.startsWith('/documents');

  // Page-wide drop target (DOC-10). A counter, because dragenter/leave fire for every child.
  const drag = {
    onDragEnter: (e: DragEvent) => {
      if (!hasFiles(e)) return;
      e.preventDefault();
      depth.current += 1;
      setDragging(true);
    },
    onDragOver: (e: DragEvent) => {
      if (hasFiles(e)) e.preventDefault();
    },
    onDragLeave: (e: DragEvent) => {
      if (!hasFiles(e)) return;
      depth.current = Math.max(0, depth.current - 1);
      if (depth.current === 0) setDragging(false);
    },
    onDrop: (e: DragEvent) => {
      if (!hasFiles(e)) return;
      e.preventDefault();
      depth.current = 0;
      setDragging(false);
      const files = Array.from(e.dataTransfer.files);
      if (files.length > 0) openUpload({ files });
    },
  };

  const sideLink = (active: boolean) =>
    `flex h-11 items-center gap-2.5 rounded-lg px-3 text-sm font-medium ${
      active ? 'bg-white text-ink shadow-[inset_3px_0_0_var(--color-accent)]' : 'text-muted hover:bg-white/60'
    }`;
  const topLink = (active: boolean) =>
    `flex h-11 items-center rounded-lg px-2.5 text-sm font-medium whitespace-nowrap ${active ? 'bg-white text-ink' : 'text-[#e8e5dc]'}`;

  return (
    // On phones the open chat replaces the page, which must not take focus behind it.
    <div className="flex min-h-screen flex-col max-md:has-[>#chat]:invisible md:flex-row" {...drag}>
      <a
        href="#main"
        className="sr-only z-50 rounded-lg bg-white px-3 py-2 focus:not-sr-only focus:fixed focus:top-2 focus:left-2"
      >
        Skip to content
      </a>

      <header className="flex flex-wrap items-center justify-between gap-x-2 bg-ink px-4 py-2.5 text-white md:hidden">
        <span className="text-sm leading-tight font-bold">Document Intelligence</span>
        <nav aria-label="Main" className="-mx-2.5 flex flex-wrap">
          <NavLink to="/" className={() => topLink(onDocuments || location.pathname === '/search')}>
            Documents
          </NavLink>
          {questions && (
            <NavLink to="/ask" className={({ isActive }) => topLink(isActive)}>
              Ask
            </NavLink>
          )}
          <NavLink to="/categories" className={({ isActive }) => topLink(isActive)}>
            Categories
          </NavLink>
          <button
            type="button"
            onClick={() => auth.signOut()}
            className="h-11 rounded-lg px-2.5 text-sm whitespace-nowrap text-[#e8e5dc]"
          >
            Sign out
          </button>
        </nav>
      </header>

      <aside className="hidden w-[232px] shrink-0 flex-col gap-6 border-r border-line-side bg-paper-2 px-4 py-6 text-ink-2 md:flex">
        <div className="flex items-center gap-2.5 px-2">
          <LogoMark size={32} />
          <div className="flex flex-col leading-tight">
            <span className="text-[15px] font-bold text-ink">Document</span>
            <span className="font-mono text-xs tracking-[0.08em] text-muted">INTELLIGENCE</span>
          </div>
        </div>
        <nav aria-label="Main" className="flex flex-col gap-1">
          <NavLink to="/" className={() => sideLink(onDocuments || location.pathname === '/search')}>
            <DocumentIcon />
            Documents
          </NavLink>
          {questions && (
            <NavLink to="/ask" className={({ isActive }) => sideLink(isActive)}>
              <QuestionIcon />
              Ask
            </NavLink>
          )}
          <NavLink to="/categories" className={({ isActive }) => sideLink(isActive)}>
            <FolderIcon />
            Categories
          </NavLink>
        </nav>
        <div className="mt-auto flex flex-col gap-3 border-t border-line-side px-2 pt-3">
          <div className="flex items-center gap-2.5">
            <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-accent text-[13px] font-semibold text-white">
              {initialsOf(user.name)}
            </div>
            <div className="flex min-w-0 flex-col">
              <span className="truncate text-sm text-ink">{user.name}</span>
              <span className="truncate text-xs text-muted">{user.username}</span>
            </div>
          </div>
          <button
            type="button"
            onClick={() => auth.signOut()}
            className="h-10 rounded-lg border border-[#c9c4b6] text-[13px] text-ink-2 hover:bg-white/60"
          >
            Sign out
          </button>
        </div>
      </aside>

      <main
        id="main"
        className={`relative flex min-w-0 flex-1 flex-col gap-5 px-8 pt-6 max-md:px-4 max-md:pt-4 ${chat ? 'pb-24' : 'pb-8 max-md:pb-4'}`}
      >
        <div className="flex flex-wrap items-center gap-3">
          <SearchBar />
          <button type="button" onClick={() => openUpload()} className="btn-primary">
            <UploadIcon />
            Upload
          </button>
        </div>
        {dragging && (
          <div
            aria-hidden="true"
            className="pointer-events-none fixed inset-3 z-30 flex items-center justify-center rounded-2xl border-2 border-dashed border-accent bg-paper/90 text-lg font-semibold text-accent"
          >
            Drop to upload: PDF, PNG, JPG or TIFF
          </div>
        )}
        {children}
      </main>
      {chat && <ChatDrawer />}
    </div>
  );
}
