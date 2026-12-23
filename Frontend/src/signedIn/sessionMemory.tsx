import { createContext, useContext, useState, type ReactNode } from 'react';

type Memory = Map<string, unknown>;

const SessionMemoryContext = createContext<Memory | null>(null);

/**
 * What a character's pages keep in the page's memory while the session lasts, such as an unsent message, so that it
 * survives a page change (WEBFORM-33). It is never written to browser storage. The signed-in frame mounts one for
 * each session and drops it with everything in it whenever that session ends or the frame stops showing it, so the
 * next player on a shared device never sees it.
 */
export function SessionMemory({ children }: { readonly children: ReactNode }) {
  const [memory] = useState<Memory>(() => new Map());
  return <SessionMemoryContext value={memory}>{children}</SessionMemoryContext>;
}

export type SetSessionState<T> = (update: T | ((current: T) => T)) => void;

/**
 * State kept under `key` for the rest of the session. The setter also works after the component is gone, as when a
 * message is sent after the player changed page.
 */
export function useSessionState<T>(key: string, initial: () => T): [T, SetSessionState<T>] {
  const memory = useContext(SessionMemoryContext);
  if (memory === null) {
    throw new Error('Session state needs the signed-in frame around it.');
  }
  if (!memory.has(key)) {
    memory.set(key, initial());
  }
  const [value, setValue] = useState(() => memory.get(key) as T);
  const [set] = useState<SetSessionState<T>>(() => (update: T | ((current: T) => T)) => {
    const next =
      typeof update === 'function' ? (update as (current: T) => T)(memory.get(key) as T) : update;
    memory.set(key, next);
    setValue(() => next);
  });
  return [value, set];
}
