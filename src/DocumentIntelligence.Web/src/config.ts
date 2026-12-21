// Build-time settings (Vite bakes VITE_* variables into the bundle; none of them is a secret).

export type AuthMode = 'entra' | 'development';

export interface EntraSettings {
  clientId: string;
  authority: string;
  apiScope: string;
}

export interface AppConfig {
  apiBaseUrl: string;
  auth: { mode: 'development' } | { mode: 'entra'; entra: EntraSettings };
}

type Env = Partial<Record<keyof ImportMetaEnv, string | undefined>>;

/**
 * Reads the configuration. Entra sign-in is used when a client ID is set (or VITE_AUTH_MODE=entra);
 * the development mode, for the API's Development scheme, is used only when asked for or, with no
 * client ID, in the Vite dev server. A production build without Entra settings refuses to start.
 */
export function readConfig(env: Env, isDev: boolean): AppConfig {
  const apiBaseUrl = (env.VITE_API_BASE_URL ?? '').trim().replace(/\/+$/, '');
  const clientId = (env.VITE_ENTRA_CLIENT_ID ?? '').trim();
  const requested = (env.VITE_AUTH_MODE ?? '').trim().toLowerCase();

  if (requested !== '' && requested !== 'entra' && requested !== 'development') {
    throw new Error(`VITE_AUTH_MODE must be "entra" or "development", not "${requested}".`);
  }

  const mode: AuthMode = requested === '' ? (clientId === '' && isDev ? 'development' : 'entra') : requested;
  if (mode === 'development') {
    return { apiBaseUrl, auth: { mode } };
  }

  const apiScope = (env.VITE_ENTRA_API_SCOPE ?? '').trim();
  const missing = [clientId === '' && 'VITE_ENTRA_CLIENT_ID', apiScope === '' && 'VITE_ENTRA_API_SCOPE'].filter(
    Boolean,
  );
  if (missing.length > 0) {
    throw new Error(`Microsoft sign-in is not configured: set ${missing.join(' and ')} (docs/deploy/entra-id.md).`);
  }

  return {
    apiBaseUrl,
    auth: {
      mode,
      entra: {
        clientId,
        authority: (env.VITE_ENTRA_AUTHORITY ?? '').trim() || 'https://login.microsoftonline.com/common',
        apiScope,
      },
    },
  };
}
