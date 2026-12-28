import { useEffect, useRef, useState } from 'react';

/**
 * Counts down from the seconds the server gave, by the time that passes here and never by the device's clock, which may
 * be wrong. The server rounds up and its answer takes a while, so newer seconds can end the time earlier, never later.
 * @param onOver Called once when the time is over.
 * @returns the whole seconds left, rounded up.
 */
export function useCountdown(seconds: number, isRunning: boolean, onOver: () => void): number {
  const [remaining, setRemaining] = useState(() => Math.ceil(seconds));
  const latestOnOver = useRef(onOver);
  latestOnOver.current = onOver;
  const earliestEnd = useRef(Infinity);

  useEffect(() => {
    if (!isRunning) {
      return undefined;
    }
    const end = Math.min(earliestEnd.current, performance.now() + seconds * 1_000);
    earliestEnd.current = end;
    let timer: ReturnType<typeof setTimeout>;
    const tick = () => {
      const msLeft = end - performance.now();
      const secondsLeft = Math.max(0, Math.ceil(msLeft / 1_000));
      setRemaining(secondsLeft);
      if (secondsLeft === 0) {
        latestOnOver.current();
      } else {
        timer = setTimeout(tick, msLeft - (secondsLeft - 1) * 1_000);
      }
    };
    tick();
    return () => clearTimeout(timer);
  }, [isRunning, seconds]);

  return remaining;
}
