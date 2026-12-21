import { describe, expect, it } from 'vitest';
import { readConfig } from './config';

describe('readConfig', () => {
  it('uses development sign-in in the dev server when no client ID is set', () => {
    expect(readConfig({ VITE_API_BASE_URL: 'http://localhost:5000/' }, true)).toEqual({
      apiBaseUrl: 'http://localhost:5000',
      auth: { mode: 'development' },
    });
  });

  it('refuses a production build without Entra settings', () => {
    expect(() => readConfig({}, false)).toThrow(/VITE_ENTRA_CLIENT_ID and VITE_ENTRA_API_SCOPE/);
  });

  it('uses Entra sign-in when a client ID is set, with the common authority by default', () => {
    const config = readConfig(
      { VITE_ENTRA_CLIENT_ID: 'spa', VITE_ENTRA_API_SCOPE: 'api://x/Documents.ReadWrite' },
      true,
    );
    expect(config.auth).toEqual({
      mode: 'entra',
      entra: {
        clientId: 'spa',
        authority: 'https://login.microsoftonline.com/common',
        apiScope: 'api://x/Documents.ReadWrite',
      },
    });
  });

  it('allows development mode in a build when asked for explicitly', () => {
    expect(readConfig({ VITE_AUTH_MODE: 'development' }, false).auth.mode).toBe('development');
  });

  it('rejects an unknown mode', () => {
    expect(() => readConfig({ VITE_AUTH_MODE: 'basic' }, true)).toThrow(/VITE_AUTH_MODE/);
  });
});
