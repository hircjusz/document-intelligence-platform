import type { Auth, SignedInUser } from './auth';

const KEY = 'docintel.development.signedIn';

/** The user the API's Development scheme signs every request in as (ADR 0015). */
export const DEVELOPMENT_USER: SignedInUser = {
  id: 'local-developer',
  name: 'Local developer',
  username: 'Development sign-in',
};

/**
 * Sign-in for the local stack, where the API runs the Development scheme and needs no token.
 * The "session" is a flag in sessionStorage, so sign-out still returns to the sign-in screen.
 */
export function createDevelopmentAuth(onChange: () => void, storage: Storage = window.sessionStorage): Auth {
  return {
    mode: 'development',
    get user() {
      return storage.getItem(KEY) === '1' ? DEVELOPMENT_USER : null;
    },
    async signIn() {
      storage.setItem(KEY, '1');
      onChange();
    },
    async signOut() {
      storage.removeItem(KEY);
      onChange();
    },
    async getAccessToken() {
      return null;
    },
  };
}
