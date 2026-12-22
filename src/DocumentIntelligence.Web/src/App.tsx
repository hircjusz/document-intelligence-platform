import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { useCallback, useMemo, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router';
import { ApiContext } from './api/ApiContext';
import { createApi } from './api/client';
import { createQueryClient } from './api/queryClient';
import { AuthContext, useAuth, type Auth } from './auth/auth';
import { Shell } from './components/Shell';
import { ToastProvider } from './components/Toasts';
import { UploadDialog } from './components/UploadDialog';
import { UploadContext, type UploadRequest } from './components/upload';
import { AskPage } from './pages/AskPage';
import { CategoriesPage } from './pages/CategoriesPage';
import { DocumentPage } from './pages/DocumentPage';
import { DocumentsPage } from './pages/DocumentsPage';
import { LoginPage, type AccessDenied } from './pages/LoginPage';
import { SearchPage } from './pages/SearchPage';

export interface AppProps {
  apiBaseUrl: string;
  /** Builds the sign-in strategy; onChange re-renders the app when the session changes. */
  makeAuth: (onChange: () => void) => Auth;
  queryClient?: QueryClient;
  fetch?: typeof fetch;
  /** For tests: render inside a router the caller provides. */
  router?: 'browser' | 'none';
}

export function App({ apiBaseUrl, makeAuth, queryClient, fetch, router = 'browser' }: AppProps) {
  const [version, setVersion] = useState(0);
  const [client] = useState(() => queryClient ?? createQueryClient());
  const [denied, setDenied] = useState<AccessDenied | null>(null);
  const [expired, setExpired] = useState(false);
  const base = useMemo(() => makeAuth(() => setVersion((v) => v + 1)), [makeAuth]);

  const auth = useMemo<Auth>(
    () => ({
      mode: base.mode,
      user: base.user,
      signIn: base.signIn,
      getAccessToken: base.getAccessToken,
      async signOut() {
        client.clear();
        setDenied(null);
        window.history.replaceState(null, '', '/');
        await base.signOut();
      },
    }),
    // version: the session changed, so read base.user again
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [base, client, version],
  );

  const api = useMemo(
    () =>
      createApi({
        baseUrl: apiBaseUrl,
        getAccessToken: base.getAccessToken,
        onAccessDenied: (userId) => setDenied({ userId }),
        onUnauthorized: () => setExpired(true),
        fetch,
      }),
    [apiBaseUrl, base, fetch],
  );

  const retry = useCallback(() => {
    setDenied(null);
    setExpired(false);
  }, []);

  const content =
    !auth.user || denied || expired ? (
      <LoginPage denied={denied} expired={expired && !!auth.user} onRetry={retry} />
    ) : (
      <Workspace />
    );

  return (
    <AuthContext.Provider value={auth}>
      <ApiContext.Provider value={api}>
        <QueryClientProvider client={client}>
          <ToastProvider>{router === 'browser' ? <BrowserRouter>{content}</BrowserRouter> : content}</ToastProvider>
        </QueryClientProvider>
      </ApiContext.Provider>
    </AuthContext.Provider>
  );
}

function Workspace() {
  const auth = useAuth();
  const [upload, setUpload] = useState<UploadRequest | null>(null);
  const open = useCallback((request?: UploadRequest) => setUpload(request ?? {}), []);

  return (
    <UploadContext.Provider value={open}>
      <Shell key={auth.user?.id}>
        <Routes>
          <Route path="/" element={<DocumentsPage />} />
          <Route path="/documents/:id" element={<DocumentPage />} />
          <Route path="/search" element={<SearchPage />} />
          <Route path="/ask" element={<AskPage />} />
          <Route path="/categories" element={<CategoriesPage />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </Shell>
      {upload && <UploadDialog request={upload} onClose={() => setUpload(null)} />}
    </UploadContext.Provider>
  );
}
