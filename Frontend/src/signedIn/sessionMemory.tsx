import {
  createContext,
  useCallback,
  useContext,
  useState,
  useSyncExternalStore,
  type ReactNode,
} from 'react';

/** The values kept for the session, and who is showing each one, so a change shows wherever it is read. */
class Memory {
  private readonly values = new Map<string, unknown>();
  private readonly listeners = new Map<string, Set<() => void>>();

  has(key: string): boolean {
    return this.values.has(key);
  }

  get(key: string): unknown {
    return this.values.get(key);
  }

  /** Sets the first value of `key`, which nobody can be showing yet. */
  start(key: string, value: unknown): void {
    this.values.set(key, value);
  }

  set(key: string, value: unknown): void {
    this.values.set(key, value);
    this.listeners.get(key)?.forEach((listener) => listener());
  }

  subscribe(key: string, listener: () => void): () => void {
    const listeners = this.listeners.get(key) ?? new Set();
    this.listeners.set(key, listeners);
    listeners.add(listener);
    return () => {
      listeners.delete(listener);
    };
  }
}

const SessionMemoryContext = createContext<Memory | null>(null);

/**
 * What a character's pages keep in the page's memory while the session lasts, such as an unsent message, so that it
 * survives a page change (WEBFORM-33). It is never written to browser storage. The signed-in frame mounts one for
 * each session and drops it with everything in it whenever that session ends or the frame stops showing it, so the
 * next player on a shared device never sees it.
 */
export function SessionMemory({
  memory,
  children,
}: {
  /** One from `useMemoryOf`, when more than one place of the frame shows the session. */
  readonly memory?: KeptMemory;
  readonly children: ReactNode;
}) {
  const [own] = useState(() => new Memory());
  return <SessionMemoryContext value={memory ?? own}>{children}</SessionMemoryContext>;
}

export type KeptMemory = Memory;

/**
 * The memory of the session, for a frame that shows the same session in more than one place. It is dropped as soon as
 * `sessionId` changes, or is `null` because the frame shows no session.
 */
export function useMemoryOf(sessionId: string | null): KeptMemory {
  const [kept, setKept] = useState(() => ({ sessionId, memory: new Memory() }));
  if (kept.sessionId === sessionId) {
    return kept.memory;
  }
  const next = { sessionId, memory: new Memory() };
  setKept(next);
  return next.memory;
}

export type SetSessionState<T> = (update: T | ((current: T) => T)) => void;

/**
 * State kept under `key` for the rest of the session. Every component that reads it shows each change, and the setter
 * also works after the component is gone, as when a message is sent after the player changed page.
 */
export function useSessionState<T>(key: string, initial: () => T): [T, SetSessionState<T>] {
  const memory = useContext(SessionMemoryContext);
  if (memory === null) {
    throw new Error('Session state needs the signed-in frame around it.');
  }
  if (!memory.has(key)) {
    memory.start(key, initial());
  }
  const subscribe = useCallback(
    (listener: () => void) => memory.subscribe(key, listener),
    [memory, key],
  );
  const value = useSyncExternalStore(subscribe, () => memory.get(key) as T);
  const set = useCallback<SetSessionState<T>>(
    (update) => {
      const next =
        typeof update === 'function' ? (update as (current: T) => T)(memory.get(key) as T) : update;
      memory.set(key, next);
    },
    [memory, key],
  );
  return [value, set];
}
