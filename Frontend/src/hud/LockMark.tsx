import type { ReactNode } from 'react';

/** A small lock followed by words that say what it means. An open lock stands out, since nothing is protected. */
export function LockMark({
  id,
  isOpen = false,
  children,
}: {
  readonly id?: string;
  readonly isOpen?: boolean;
  readonly children: ReactNode;
}) {
  return (
    <span id={id} className={isOpen ? 'lock-mark lock-mark-open' : 'lock-mark'}>
      <svg viewBox="0 0 16 16" aria-hidden="true">
        <path
          d={isOpen ? 'M5 7V4a3 3 0 0 1 6 0' : 'M5 7V5a3 3 0 0 1 6 0v2'}
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
        />
        <rect x="3" y="7" width="10" height="7" fill="currentColor" />
      </svg>
      {children}
    </span>
  );
}
