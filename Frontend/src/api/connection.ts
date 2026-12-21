import { useSyncExternalStore } from 'react';

let connected = true;
const listeners = new Set<() => void>();

function report(isConnected: boolean): void {
  if (connected !== isConnected) {
    connected = isConnected;
    listeners.forEach((listener) => listener());
  }
}

/** `AbortSignal.timeout` is missing before Safari 16. */
function abortAfter(timeoutMs: number): AbortSignal {
  if (typeof AbortSignal.timeout === 'function') {
    return AbortSignal.timeout(timeoutMs);
  }
  const controller = new AbortController();
  setTimeout(
    () => controller.abort(new DOMException('No answer in time.', 'TimeoutError')),
    timeoutMs,
  );
  return controller.signal;
}

/** `AbortSignal.any` is missing before Safari 17.4. */
function abortOnEither(one: AbortSignal, other: AbortSignal): AbortSignal {
  const controller = new AbortController();
  for (const signal of [one, other]) {
    if (signal.aborted) {
      controller.abort(signal.reason);
    }
    signal.addEventListener('abort', () => controller.abort(signal.reason), { once: true });
  }
  return controller.signal;
}

/**
 * Makes a `fetch` that records whether the server answered; an error answer is an answer too (SPEC-58). A network
 * that drops everything silently never ends a request, so it gives up after `timeoutMs`, which counts as no answer. A
 * request the caller cancels through its own signal says nothing about the connection.
 */
export function fetchWithin(timeoutMs: number): typeof fetch {
  return async (input, init) => {
    const ownSignal = init?.signal ?? null;
    const limit = abortAfter(timeoutMs);
    const signal = ownSignal === null ? limit : abortOnEither(ownSignal, limit);
    try {
      const response = await fetch(input, { ...init, signal });
      report(true);
      return response;
    } catch (error: unknown) {
      if (ownSignal?.aborted !== true) {
        report(false);
      }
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
