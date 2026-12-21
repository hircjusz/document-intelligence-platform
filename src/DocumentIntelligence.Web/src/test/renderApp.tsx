import { render } from '@testing-library/react';
import { App } from '../App';
import { createQueryClient } from '../api/queryClient';
import { createDevelopmentAuth } from '../auth/developmentAuth';

/** Renders the whole panel in development-auth mode against a fake API, at the given URL. */
export function renderApp(fetchFn: typeof fetch, { path = '/', signedIn = true } = {}) {
  window.history.replaceState(null, '', path);
  if (signedIn) window.sessionStorage.setItem('docintel.development.signedIn', '1');
  const queryClient = createQueryClient();
  queryClient.setDefaultOptions({ queries: { retry: false, staleTime: 0 } });
  return render(
    <App
      apiBaseUrl="http://api.test"
      makeAuth={(onChange) => createDevelopmentAuth(onChange)}
      queryClient={queryClient}
      fetch={fetchFn}
    />,
  );
}
