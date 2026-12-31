import { useEffect, useRef } from 'react';
import { useLoad, type Load } from '../api/useLoad';

/**
 * Reads something of the breached network, again whenever `attempt` changes.
 * @param isLostAccess Closes the page when the answer says that the connection is over.
 */
export function useBreachLoad<T>(
  read: () => Promise<T>,
  attempt: number,
  isLostAccess: (code: string) => boolean,
): Load<T> {
  const load = useLoad(read, attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  return load;
}
