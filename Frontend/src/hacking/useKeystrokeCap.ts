import { useEffect, useRef, useState } from 'react';

/** How long **Input too fast** stays after the last dropped key. */
const cueMs = 1_000;

export interface KeystrokeCap {
  /** Whether keys are being dropped. */
  readonly isTooFast: boolean;
  /**
   * Says whether a key typed now counts, and counts it.
   * @param earliest The moment, by `performance.now()`, before which this key does not count in any case.
   */
  readonly take: (earliest?: number) => boolean;
}

/** Lets in at most `maxKeystrokesPerSecond` keys in any second (SPEC-26); the others are dropped. */
export function useKeystrokeCap(maxKeystrokesPerSecond: number): KeystrokeCap {
  const [isTooFast, setIsTooFast] = useState(false);
  const lastTaken = useRef<readonly number[]>([]);
  const cueTimer = useRef<ReturnType<typeof setTimeout>>(undefined);

  useEffect(() => () => clearTimeout(cueTimer.current), []);

  return {
    isTooFast,
    take(earliest = 0) {
      const now = performance.now();
      const inTheLastSecond = lastTaken.current.filter((moment) => now - moment < 1_000);
      if (now < earliest || inTheLastSecond.length >= maxKeystrokesPerSecond) {
        setIsTooFast(true);
        clearTimeout(cueTimer.current);
        cueTimer.current = setTimeout(() => setIsTooFast(false), cueMs);
        return false;
      }
      lastTaken.current = [...inTheLastSecond, now];
      return true;
    },
  };
}
