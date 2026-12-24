import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLoad, type Load } from '../api/useLoad';
import { useLiveSignal } from '../liveUpdates/LiveSignals';
import { loadNewsFeed, retryAfterFailureSeconds, type NewsFeed } from './newsFeed';

const minimumWaitSeconds = 5;
/** Also keeps the wait inside what a browser timer can count. */
const maximumWaitSeconds = 3600;

export interface NewsFeedState {
  readonly load: Load<NewsFeed>;
  /** The last feed read, kept while it is read again, so the page and an open story stay in place. */
  readonly last: NewsFeed | null;
  readonly reload: () => void;
}

/**
 * The news feed, read again on each live signal, after each reconnect, and when the server said a story starts or
 * ends. The server counts that wait, as a device's clock may be wrong. A read that failed is tried again later, since
 * the wait it would have brought is unknown.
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
  const waitSeconds = waitAfter(load);

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  useEffect(() => {
    if (waitSeconds === null) {
      return undefined;
    }
    const timer = setTimeout(() => setAttempt((count) => count + 1), waitSeconds * 1000);
    return () => clearTimeout(timer);
  }, [attempt, waitSeconds]);

  useLiveSignal('feed', reload);

  return { load, last: last.current, reload };
}

/** How long to wait before the feed is read again; `null` while it is read, and when nothing is coming. */
function waitAfter(load: Load<NewsFeed>): number | null {
  if (load.state === 'failed') {
    return retryAfterFailureSeconds;
  }
  if (load.state === 'loading' || load.value.nextChangeInSeconds === null) {
    return null;
  }
  return Math.min(maximumWaitSeconds, Math.max(minimumWaitSeconds, load.value.nextChangeInSeconds));
}
