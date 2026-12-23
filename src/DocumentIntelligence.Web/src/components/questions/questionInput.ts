import type { KeyboardEvent } from 'react';

/** The API's limit for a question. */
export const QUESTION_MAX_LENGTH = 500;

/** Enter asks; Shift+Enter starts a new line, and Enter that ends an IME composition does nothing. */
export function submitOnEnter(e: KeyboardEvent, submit: () => void) {
  if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
    e.preventDefault();
    submit();
  }
}
