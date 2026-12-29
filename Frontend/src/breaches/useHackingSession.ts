import { useCallback, useEffect, useRef, useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { loadHackingSession, type HackingSession } from './hackingSession';

/** The server closes the connection after 2 minutes of silence (SPEC-68). */
const contactMs = 30_000;

/**
 * How soon a lost request is repeated. In a hidden tab the browser slows the regular contact down to one a minute, so
 * waiting for the next could be too late.
 */
const retryMs = 5_000;

/** Whether the answer left the server before the network opened: it cannot close again while the session lasts. */
function isOlder(answer: HackingSession, shown: HackingSession): boolean {
  return (
    answer.sessionId === shown.sessionId && answer.breachHref === null && shown.breachHref !== null
  );
}

/**
 * Keeps the hacking session alive while the page is open, also in the background, and learns from the answers what became
 * of it. An answer that does not come changes nothing: the page stays, and soon asks again.
 * @param isLostAccess Told the code of each failure; it takes the page away when the session or the device is gone.
 */
export function useHackingSession(first: HackingSession, isLostAccess: (code: string) => boolean) {
  const client = useDeviceApiClient();
  const [session, setSession] = useState(first);
  const { href } = session;
  const isShown = useRef(true);
  const retry = useRef<number>(undefined);
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  const check = useCallback(async () => {
    window.clearTimeout(retry.current);
    try {
      const found = await loadHackingSession(client, href);
      setSession((shown) => (isOlder(found, shown) ? shown : found));
    } catch (error: unknown) {
      if (isShown.current && !isLostAccessRef.current(errorCodeOf(error))) {
        window.clearTimeout(retry.current);
        retry.current = window.setTimeout(() => void check(), retryMs);
      }
    }
  }, [client, href]);

  useEffect(() => {
    isShown.current = true;
    const checkNow = () => void check();
    const checkWhenVisible = () => {
      if (document.visibilityState === 'visible') {
        checkNow();
      }
    };
    const timer = window.setInterval(checkNow, contactMs);
    window.addEventListener('pageshow', checkNow);
    document.addEventListener('visibilitychange', checkWhenVisible);
    return () => {
      isShown.current = false;
      window.clearInterval(timer);
      window.clearTimeout(retry.current);
      window.removeEventListener('pageshow', checkNow);
      document.removeEventListener('visibilitychange', checkWhenVisible);
    };
  }, [check]);

  return { session, check };
}
