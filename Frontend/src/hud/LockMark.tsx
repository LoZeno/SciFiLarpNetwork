import type { ReactNode } from 'react';

/** A small lock followed by words that say what it means. */
export function LockMark({ id, children }: { readonly id?: string; readonly children: ReactNode }) {
  return (
    <span id={id} className="lock-mark">
      <svg viewBox="0 0 16 16" aria-hidden="true">
        <path d="M5 7V5a3 3 0 0 1 6 0v2" fill="none" stroke="currentColor" strokeWidth="2" />
        <rect x="3" y="7" width="10" height="7" fill="currentColor" />
      </svg>
      {children}
    </span>
  );
}
