import { useEffect, useRef, type ReactNode } from 'react';
import { StatusMessage } from './StatusMessage';

/** How long a success notice such as "Your message was sent." stays before it closes by itself. */
export const successNoticeDurationMs = 6_000;

/**
 * A green notice that says what the player has just done, and asks to be closed after
 * {@link successNoticeDurationMs}. Give it a new `key` for each new notice so its time starts again.
 */
export function SuccessNotice({
  onClose,
  children,
}: {
  readonly onClose: () => void;
  readonly children: ReactNode;
}) {
  const latestOnClose = useRef(onClose);
  latestOnClose.current = onClose;

  useEffect(() => {
    const timer = setTimeout(() => latestOnClose.current(), successNoticeDurationMs);
    return () => clearTimeout(timer);
  }, []);

  return <StatusMessage kind="success">{children}</StatusMessage>;
}
