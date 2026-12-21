import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

if (typeof window !== 'undefined') {
  // jsdom does not lay out, so it has no scrollIntoView.
  Element.prototype.scrollIntoView = () => {};
}

afterEach(() => {
  if (typeof window !== 'undefined') {
    cleanup();
    window.sessionStorage.clear();
  }
});
