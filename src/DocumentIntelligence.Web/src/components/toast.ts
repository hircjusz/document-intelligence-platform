import { createContext, useContext } from 'react';

export interface ToastInput {
  message: string;
  kind?: 'info' | 'error';
  action?: { label: string; onClick: () => void };
  /** How long the toast stays; defaults to 6 s, 8 s with an action (DOC-8). */
  durationMs?: number;
}

export const ToastContext = createContext<((toast: ToastInput) => void) | null>(null);

export function useToast(): (toast: ToastInput) => void {
  const show = useContext(ToastContext);
  if (!show) {
    throw new Error('useToast needs a ToastContext provider.');
  }
  return show;
}
