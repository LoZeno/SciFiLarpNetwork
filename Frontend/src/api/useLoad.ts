import { useEffect, useRef, useState } from 'react';
import { errorCodeOf } from '../networks/useDeviceNetworks';

export type Load<T> =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly value: T }
  | { readonly state: 'failed'; readonly code: string };

/**
 * Reads something from the server, and reads it again whenever `attempt` changes. From that moment it is loading, so
 * the previous answer is never shown as if it were the new one, not even for an instant.
 */
export function useLoad<T>(read: () => Promise<T>, attempt: number): Load<T> {
  const readRef = useRef(read);
  readRef.current = read;
  const [answer, setAnswer] = useState<{ readonly attempt: number; readonly load: Load<T> }>();

  useEffect(() => {
    let active = true;
    const settle = (load: Load<T>) => {
      if (active) {
        setAnswer({ attempt, load });
      }
    };
    readRef.current().then(
      (value) => settle({ state: 'loaded', value }),
      (error: unknown) => settle({ state: 'failed', code: errorCodeOf(error) }),
    );
    return () => {
      active = false;
    };
  }, [attempt]);

  return answer?.attempt === attempt ? answer.load : { state: 'loading' };
}
