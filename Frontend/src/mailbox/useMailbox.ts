import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLoad, type Load } from '../api/useLoad';
import { useLiveUpdates } from '../liveUpdates/liveUpdates';
import { loadMailbox, type Mailbox } from './mailbox';

export interface MailboxState {
  readonly load: Load<Mailbox>;
  /** The last mailbox read, kept while it is read again, so the page and an open draft stay in place. */
  readonly last: Mailbox | null;
  /** Counts the live "inbox changed" signals and reconnects, so what shows the inbox can read it again. */
  readonly changes: number;
  readonly reload: () => void;
}

/**
 * The mailbox resource, with its unread count kept up to date by the live updates. A failure that says the session
 * or the device is no longer known goes on through `isLostAccess`.
 */
export function useMailbox(
  client: ApiClient,
  href: string,
  isLostAccess: (code: string) => boolean,
): MailboxState {
  const [attempt, setAttempt] = useState(0);
  const [changes, setChanges] = useState(0);
  const load = useLoad(() => loadMailbox(client, href), attempt);
  const last = useRef<Mailbox | null>(null);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const reload = () => setAttempt((count) => count + 1);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  useLiveUpdates(
    client,
    last.current?.liveHref ?? null,
    last.current?.sessionHref ?? null,
    isLostAccess,
    'inbox',
    () => {
      reload();
      setChanges((count) => count + 1);
    },
  );

  return { load, last: last.current, changes, reload };
}
