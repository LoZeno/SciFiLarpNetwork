import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { useLoad } from '../api/useLoad';
import { useLiveSignal } from '../liveUpdates/LiveSignals';
import { loadBreachAlerts, type BreachAlertList } from './breachAlerts';

export interface BreachAlertsState {
  /** The last list read, kept while it is read again and after a failed read; `null` before the first. */
  readonly last: BreachAlertList | null;
  /** Changes with each list read. */
  readonly reading: number;
  /** The code of the error of the latest read. */
  readonly failure: string | null;
  readonly reload: () => void;
}

/**
 * The character's breach alerts, read again on each live signal and after each reconnect.
 * @param href The alerts; `null` for a character who gets none, whose list never loads.
 */
export function useBreachAlerts(
  client: ApiClient,
  href: string | null,
  isLostAccess: (code: string) => boolean,
): BreachAlertsState {
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(
    () =>
      href === null
        ? new Promise<BreachAlertList>(() => undefined)
        : loadBreachAlerts(client, href),
    attempt,
  );
  const last = useRef<{ readonly list: BreachAlertList; readonly reading: number } | null>(null);
  if (load.state === 'loaded') {
    last.current = { list: load.value, reading: attempt };
  }
  const reload = () => setAttempt((count) => count + 1);
  const failure = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failure !== null) {
      isLostAccessRef.current(failure);
    }
  }, [failure]);

  useLiveSignal('alerts', reload);

  return {
    last: last.current?.list ?? null,
    reading: last.current?.reading ?? 0,
    failure,
    reload,
  };
}
