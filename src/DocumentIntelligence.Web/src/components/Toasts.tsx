import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import { ToastContext, type ToastInput } from './toast';

interface ShownToast extends ToastInput {
  id: number;
}

/** One toast at a time in a polite live region, as in the mockup. */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<ShownToast | null>(null);
  const next = useRef(1);

  const show = useCallback((input: ToastInput) => setToast({ ...input, id: next.current++ }), []);

  useEffect(() => {
    if (!toast) {
      return;
    }
    const ms = toast.durationMs ?? (toast.action ? 8000 : 6000);
    const timer = window.setTimeout(() => setToast((t) => (t?.id === toast.id ? null : t)), ms);
    return () => window.clearTimeout(timer);
  }, [toast]);

  return (
    <ToastContext.Provider value={show}>
      {children}
      <div
        role="status"
        aria-live="polite"
        className="pointer-events-none fixed inset-x-0 bottom-4 z-40 flex justify-center px-4"
      >
        {toast && (
          <div
            className={`pointer-events-auto flex w-full max-w-xl items-center gap-3 rounded-[10px] border py-2 pr-2 pl-4 text-sm shadow-sm ${
              toast.kind === 'error'
                ? 'border-danger-line bg-danger-soft text-danger-text'
                : 'border-accent-line bg-accent-soft text-accent-hover'
            }`}
          >
            <span className="flex-1 leading-normal">{toast.message}</span>
            {toast.action && (
              <button
                type="button"
                onClick={() => {
                  toast.action!.onClick();
                  setToast(null);
                }}
                className="h-9 rounded-lg border border-current px-3.5 text-sm font-semibold"
              >
                {toast.action.label}
              </button>
            )}
            <button
              type="button"
              onClick={() => setToast(null)}
              aria-label="Dismiss"
              className="h-9 w-9 text-xl leading-none"
            >
              ×
            </button>
          </div>
        )}
      </div>
    </ToastContext.Provider>
  );
}
