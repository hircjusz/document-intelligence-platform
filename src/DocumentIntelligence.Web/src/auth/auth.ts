import { createContext, useContext } from 'react';
import type { AuthMode } from '../config';

export interface SignedInUser {
  /** The user ID the API sees (Entra object ID, or "local-developer" in development mode). */
  id?: string;
  name: string;
  username: string;
}

export interface Auth {
  mode: AuthMode;
  user: SignedInUser | null;
  /** Starts sign-in; with selectAccount the account picker is shown even if a session exists. */
  signIn: (options?: { selectAccount?: boolean }) => Promise<void>;
  /** Ends the session and returns to the sign-in screen. */
  signOut: () => Promise<void>;
  /** Access token for the API, or null when no token is needed (development mode). */
  getAccessToken: () => Promise<string | null>;
}

export const AuthContext = createContext<Auth | null>(null);

export function useAuth(): Auth {
  const auth = useContext(AuthContext);
  if (!auth) {
    throw new Error('useAuth needs an AuthContext provider.');
  }
  return auth;
}

export function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  const letters = parts.length > 1 ? [parts[0]![0], parts[parts.length - 1]![0]] : [parts[0]?.[0], parts[0]?.[1]];
  return letters.filter(Boolean).join('').toUpperCase() || '?';
}
