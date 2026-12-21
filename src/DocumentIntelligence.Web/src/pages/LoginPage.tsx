import { useState } from 'react';
import { useAuth } from '../auth/auth';
import { LogoMark, MicrosoftLogo } from '../components/icons';

/** Microsoft's own pages for sign-in help and new personal accounts (AUTH-4). */
export const HELP_URL = 'https://support.microsoft.com/account-billing';
export const SIGNUP_URL = 'https://signup.live.com/';

export interface AccessDenied {
  userId?: string;
}

/** Sign-in screen (AUTH-1), with the access-denied state for users not on the allowlist (AUTH-2). */
export function LoginPage({
  denied,
  expired,
  onRetry,
}: {
  denied?: AccessDenied | null;
  expired?: boolean;
  onRetry?: () => void;
}) {
  const auth = useAuth();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const development = auth.mode === 'development';

  async function signIn(selectAccount: boolean) {
    setBusy(true);
    setError(null);
    try {
      onRetry?.();
      await auth.signIn({ selectAccount });
    } catch {
      setError('Sign-in did not finish. Try again.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-paper-2 p-6">
      <main className="flex w-full max-w-[420px] flex-col gap-6 rounded-2xl border border-line bg-white p-10 max-sm:p-6">
        <div className="flex items-center gap-3">
          <LogoMark size={40} />
          <div className="text-lg font-bold">Document Intelligence</div>
        </div>
        <div className="flex flex-col gap-2">
          <h1 className="text-2xl font-bold">Sign in</h1>
          <p className="text-[15px] leading-normal text-muted">Upload, read and search your documents in one place.</p>
        </div>

        <div role="alert">
          {denied && (
            <div className="rounded-[10px] border border-danger-line bg-danger-soft px-3.5 py-3 text-sm leading-normal text-danger-text">
              <strong className="text-danger-strong">Sign-in failed.</strong> Your account doesn’t have access to this
              workspace yet. Ask your administrator to add you, or sign in with another account.
              {denied.userId && (
                <span className="mt-2 block">
                  Your user ID: <code className="font-mono text-xs break-all select-all">{denied.userId}</code>
                </span>
              )}
            </div>
          )}
          {expired && !denied && (
            <div className="rounded-[10px] border border-line-strong bg-paper px-3.5 py-3 text-sm leading-normal text-ink-2">
              Your session ended. Sign in again to continue.
            </div>
          )}
          {error && (
            <div className="rounded-[10px] border border-danger-line bg-danger-soft px-3.5 py-3 text-sm text-danger-text">
              {error}
            </div>
          )}
        </div>

        <div className="flex flex-col gap-2.5">
          {development ? (
            <>
              <button
                type="button"
                disabled={busy}
                onClick={() => signIn(false)}
                className="flex h-12 items-center justify-center gap-2.5 rounded-[10px] border border-line-strong bg-white text-[15px] font-semibold hover:bg-hover"
              >
                Continue as local developer
              </button>
              <p className="text-[13px] leading-normal text-muted">
                Development mode: the local API signs every request in as{' '}
                <span className="font-mono">local-developer</span>. Microsoft sign-in is used when the panel is
                configured for Entra ID.
              </p>
            </>
          ) : (
            <>
              <button
                type="button"
                disabled={busy}
                onClick={() => signIn(!!denied)}
                className="flex h-12 items-center justify-center gap-2.5 rounded-[10px] border border-line-strong bg-white text-[15px] font-semibold hover:bg-hover"
              >
                <MicrosoftLogo />
                {denied ? 'Sign in with another account' : 'Sign in with Microsoft'}
              </button>
              <p className="text-[13px] leading-normal text-muted">
                Works with work or school accounts and personal Microsoft accounts (Outlook, Hotmail).
              </p>
            </>
          )}
          {denied && (
            <button type="button" onClick={() => auth.signOut()} className="btn self-start">
              Sign out
            </button>
          )}
        </div>

        <div className="flex flex-col gap-1.5 border-t border-line pt-4 text-sm">
          <a href={HELP_URL} target="_blank" rel="noreferrer">
            Can’t sign in? Get help
          </a>
          <a href={SIGNUP_URL} target="_blank" rel="noreferrer">
            No account yet? Create a free account
          </a>
        </div>
      </main>
    </div>
  );
}
