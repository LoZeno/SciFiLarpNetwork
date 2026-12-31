import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { markAlertsSeen, type BreachAlert } from '../breachAlerts/breachAlerts';
import { useBreachAlerts } from '../breachAlerts/useBreachAlerts';

const retryAfterFailureMs = 30_000;

/** Lost access is left to the page shown and to the live connection, which both notice it too. */
const leaveToFrame = () => false;

/**
 * The breach alerts the character has not seen on any device, also those from before the page frame opened (SPEC-70).
 * @returns the alerts, and a function that marks them as seen.
 */
export function useNewAlerts(
  client: ApiClient,
  alertsHref: string | null,
): { readonly alerts: readonly BreachAlert[]; readonly close: () => void } {
  const { last, failure, reload } = useBreachAlerts(client, alertsHref, leaveToFrame);
  const [closedIds, setClosedIds] = useState<ReadonlySet<string>>(new Set());
  const alerts = (last?.alerts ?? []).filter(
    ({ alertId, isNew }) => isNew && !closedIds.has(alertId),
  );
  const reloadRef = useRef(reload);
  reloadRef.current = reload;

  useEffect(() => {
    if (failure === null) {
      return undefined;
    }
    const retry = setTimeout(() => reloadRef.current(), retryAfterFailureMs);
    return () => clearTimeout(retry);
  }, [failure]);

  return {
    alerts,
    close: () => {
      if (last !== null && alerts.length > 0) {
        const ids = alerts.map(({ alertId }) => alertId);
        setClosedIds(new Set([...closedIds, ...ids]));
        // An answer that is lost only means that the player is told again at their next sign-in.
        markAlertsSeen(client, last, ids).catch(() => undefined);
      }
    },
  };
}
