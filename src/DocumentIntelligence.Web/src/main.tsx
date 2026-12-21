import '@fontsource/ibm-plex-mono/400.css';
import '@fontsource/ibm-plex-mono/500.css';
import '@fontsource/ibm-plex-mono/600.css';
import '@fontsource/ibm-plex-sans/400.css';
import '@fontsource/ibm-plex-sans/500.css';
import '@fontsource/ibm-plex-sans/600.css';
import '@fontsource/ibm-plex-sans/700.css';
import './index.css';

import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import type { Auth } from './auth/auth';
import { createDevelopmentAuth } from './auth/developmentAuth';
import { readConfig } from './config';

async function start() {
  const root = createRoot(document.getElementById('root')!);
  try {
    const config = readConfig(import.meta.env, import.meta.env.DEV);
    let makeAuth: (onChange: () => void) => Auth;
    if (config.auth.mode === 'entra') {
      const { createEntraAuth, createEntraClient } = await import('./auth/entraAuth');
      const settings = config.auth.entra;
      const client = await createEntraClient(settings);
      makeAuth = () => createEntraAuth(client, settings);
    } else {
      makeAuth = (onChange) => createDevelopmentAuth(onChange);
    }
    root.render(
      <StrictMode>
        <App apiBaseUrl={config.apiBaseUrl} makeAuth={makeAuth} />
      </StrictMode>,
    );
  } catch (error) {
    root.render(
      <main className="mx-auto max-w-xl p-8 font-sans">
        <h1 className="text-xl font-semibold">The panel could not start</h1>
        <p className="mt-2 text-sm text-muted">{error instanceof Error ? error.message : String(error)}</p>
      </main>,
    );
  }
}

void start();
