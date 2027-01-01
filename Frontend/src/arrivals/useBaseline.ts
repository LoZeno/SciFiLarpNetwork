import { useEffect } from 'react';
import { useSessionState } from '../signedIn/sessionMemory';

/**
 * Remembers the first value that is read as the baseline later ones are compared with. It lasts as long as the session,
 * also while the notice is away during a remote breach (SPEC-50).
 * @returns the baseline, and a function that makes the latest value the new one.
 */
export function useBaseline<T>(key: string, latest: T | null): readonly [T | null, () => void] {
  const [baseline, setBaseline] = useSessionState<T | null>(key, () => null);
  useEffect(() => {
    if (baseline === null && latest !== null) {
      setBaseline(latest);
    }
  }, [baseline, latest, setBaseline]);
  return [baseline, () => setBaseline(latest)];
}
