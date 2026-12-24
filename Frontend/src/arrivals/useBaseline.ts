import { useState } from 'react';

/**
 * Remembers the first value that is read as the baseline later ones are compared with.
 * @returns the baseline, and a function that makes the latest value the new one.
 */
export function useBaseline<T>(latest: T | null): readonly [T | null, () => void] {
  const [baseline, setBaseline] = useState<T | null>(latest);
  if (baseline === null && latest !== null) {
    setBaseline(latest);
  }
  return [baseline, () => setBaseline(latest)];
}
