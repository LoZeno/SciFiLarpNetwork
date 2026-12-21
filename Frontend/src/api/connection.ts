import { useSyncExternalStore } from 'react';

let connected = true;
const listeners = new Set<() => void>();

function report(isConnected: boolean): void {
  if (connected !== isConnected) {
    connected = isConnected;
    listeners.forEach((listener) => listener());
  }
}

/**
 * Makes a `fetch` that records whether the server answered; an error answer is an answer too (SPEC-58). A network
 * that drops everything silently never ends a request, so it gives up after `timeoutMs`, which counts as no answer.
 */
export function fetchWithin(timeoutMs: number): typeof fetch {
  return async (input, init) => {
    try {
      const response = await fetch(input, { ...init, signal: AbortSignal.timeout(timeoutMs) });
      report(true);
      return response;
    } catch (error: unknown) {
      report(false);
      throw error;
    }
  };
}

function subscribe(listener: () => void): () => void {
  const goOffline = () => report(false);
  listeners.add(listener);
  window.addEventListener('offline', goOffline);
  return () => {
    listeners.delete(listener);
    window.removeEventListener('offline', goOffline);
  };
}

/** Whether the last request got an answer and the browser has not reported that it is offline since. */
export function useIsConnected(): boolean {
  return useSyncExternalStore(subscribe, () => connected);
}
