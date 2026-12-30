import { useRef } from 'react';

/** Allows for the rounding of times, so that typing exactly at the cap loses no key. */
const tolerance = 1e-6;

/**
 * Says whether a key typed now counts, and counts it. At most `maxKeystrokesPerSecond` keys count each second, with at
 * most one second of keys saved up, so typing faster gives exactly as much as typing at the cap (SPEC-73).
 * @param isResumed Starts with nothing saved up, so that closing and opening a game again earns no keys.
 */
export function useKeystrokeCap(maxKeystrokesPerSecond: number, isResumed = false): () => boolean {
  const saved = useRef<{ readonly keys: number; readonly at: number }>(undefined);
  saved.current ??= { keys: isResumed ? 0 : maxKeystrokesPerSecond, at: performance.now() };

  return () => {
    const { keys, at } = saved.current!;
    const now = performance.now();
    const refilled = keys + ((now - at) / 1_000) * maxKeystrokesPerSecond;
    const available = Math.min(maxKeystrokesPerSecond, refilled);
    const counts = available >= 1 - tolerance;
    saved.current = { keys: counts ? Math.max(0, available - 1) : available, at: now };
    return counts;
  };
}
