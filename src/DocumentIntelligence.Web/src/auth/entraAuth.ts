import {
  InteractionRequiredAuthError,
  PublicClientApplication,
  type AccountInfo,
  type Configuration,
} from '@azure/msal-browser';
import type { EntraSettings } from '../config';
import type { Auth, SignedInUser } from './auth';

function userOf(account: AccountInfo | null): SignedInUser | null {
  if (!account) {
    return null;
  }
  const oid = account.idTokenClaims?.oid;
  return {
    id: typeof oid === 'string' ? oid : account.localAccountId,
    name: account.name || account.username,
    username: account.username,
  };
}

/**
 * Creates and initializes the MSAL client (auth code flow with PKCE, ADR 0006) and finishes a
 * redirect sign-in if the page was opened by one. Tokens stay in sessionStorage.
 */
export async function createEntraClient(settings: EntraSettings): Promise<PublicClientApplication> {
  const configuration: Configuration = {
    auth: {
      clientId: settings.clientId,
      authority: settings.authority,
      redirectUri: `${window.location.origin}/`,
      postLogoutRedirectUri: `${window.location.origin}/`,
    },
    cache: { cacheLocation: 'sessionStorage' },
  };
  const client = new PublicClientApplication(configuration);
  await client.initialize();
  const result = await client.handleRedirectPromise();
  const account = result?.account ?? client.getActiveAccount() ?? client.getAllAccounts()[0] ?? null;
  client.setActiveAccount(account);
  return client;
}

export function createEntraAuth(client: PublicClientApplication, settings: EntraSettings): Auth {
  const scopes = [settings.apiScope];
  return {
    mode: 'entra',
    get user() {
      return userOf(client.getActiveAccount());
    },
    async signIn(options) {
      await client.loginRedirect({ scopes, prompt: options?.selectAccount ? 'select_account' : undefined });
    },
    async signOut() {
      const account = client.getActiveAccount();
      await client.logoutRedirect({ account: account ?? undefined });
    },
    async getAccessToken() {
      const account = client.getActiveAccount();
      if (!account) {
        return null;
      }
      try {
        return (await client.acquireTokenSilent({ scopes, account })).accessToken;
      } catch (error) {
        if (error instanceof InteractionRequiredAuthError) {
          await client.acquireTokenRedirect({ scopes, account });
        }
        throw error;
      }
    },
  };
}
