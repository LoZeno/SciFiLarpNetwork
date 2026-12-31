import { useEffect, useRef } from 'react';
import type { Load } from '../api/useLoad';
import { retryAfterFailureSeconds } from './newsFeed';

const minimumWaitSeconds = 5;
/** Also keeps the wait inside what a browser timer can count. */
const maximumWaitSeconds = 3600;

interface ChangingNews {
  readonly nextChangeInSeconds: number | null;
}

/**
 * Reads news again when the server said a story starts or ends. The server counts that wait, as a device's clock may be
 * wrong. A read that failed is tried again later, since the wait it would have brought is unknown.
 */
export function useReadAgainWhenDue(
  load: Load<ChangingNews>,
  attempt: number,
  readAgain: () => void,
): void {
  const readAgainRef = useRef(readAgain);
  readAgainRef.current = readAgain;
  const waitSeconds = waitAfter(load);

  useEffect(() => {
    if (waitSeconds === null) {
      return undefined;
    }
    const timer = setTimeout(() => readAgainRef.current(), waitSeconds * 1000);
    return () => clearTimeout(timer);
  }, [attempt, waitSeconds]);
}

/** How long to wait before the news is read again; `null` while it is read, and when nothing is coming. */
function waitAfter(load: Load<ChangingNews>): number | null {
  if (load.state === 'failed') {
    return retryAfterFailureSeconds;
  }
  if (load.state === 'loading' || load.value.nextChangeInSeconds === null) {
    return null;
  }
  return Math.min(maximumWaitSeconds, Math.max(minimumWaitSeconds, load.value.nextChangeInSeconds));
}
