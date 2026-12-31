import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLoad, type Load } from '../api/useLoad';
import { useLiveSignal } from '../liveUpdates/LiveSignals';
import { loadNewsFeed, type NewsFeed } from './newsFeed';
import { useReadAgainWhenDue } from './useReadAgainWhenDue';

export interface NewsFeedState {
  readonly load: Load<NewsFeed>;
  /** The last feed read, kept while it is read again, so the page and an open story stay in place. */
  readonly last: NewsFeed | null;
  readonly reload: () => void;
}

/**
 * The news feed, read again on each live signal, after each reconnect, and when the server said a story starts or
 * ends.
 * @param href The news feed; `null` for a character without one, whose feed never loads.
 */
export function useNewsFeed(
  client: ApiClient,
  href: string | null,
  isLostAccess: (code: string) => boolean,
): NewsFeedState {
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(
    () => (href === null ? new Promise<NewsFeed>(() => undefined) : loadNewsFeed(client, href)),
    attempt,
  );
  const last = useRef<NewsFeed | null>(null);
  if (load.state === 'loaded') {
    last.current = load.value;
  }
  const reload = () => setAttempt((count) => count + 1);
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;
  const failedCode = load.state === 'failed' ? load.code : null;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  useReadAgainWhenDue(load, attempt, reload);
  useLiveSignal('feed', reload);

  return { load, last: last.current, reload };
}
