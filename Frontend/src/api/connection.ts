import { useSyncExternalStore } from 'react';
import { sirenMediaType } from './siren';

let connected = true;
const listeners = new Set<() => void>();

function report(isConnected: boolean): void {
  if (connected !== isConnected) {
    connected = isConnected;
    listeners.forEach((listener) => listener());
  }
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
 * Whether the server itself answered. Its errors are Siren entities; an error without one, such as a 502 page, comes
 * from the proxy in front of it, which answers when the server is down.
 */
function isFromServer(response: Response): boolean {
  const type = response.headers.get('content-type')?.split(';', 1)[0]?.trim();
  return response.ok || type === sirenMediaType;
}

/**
 * Makes a `fetch` that records whether the server answered; an error answer from it is an answer too (SPEC-58). A network
 * that drops everything silently never ends a request, so it gives up after `timeoutMs`, which counts as no answer.
 * The limit is only for the answer to start: a body that is still arriving is not cut off. A request the caller cancels
 * through its own signal says nothing about the connection.
 *
 * @param timeoutMs `null` waits as long as the server takes, still recording whether it answered.
 */
export function fetchWithin(timeoutMs: number | null): typeof fetch {
  return async (input, init) => {
    const ownSignal = init?.signal ?? null;
    const limit = new AbortController();
    const timer =
      timeoutMs === null
        ? undefined
        : setTimeout(
            () => limit.abort(new DOMException('No answer in time.', 'TimeoutError')),
            timeoutMs,
          );
    const signal = ownSignal === null ? limit.signal : abortOnEither(ownSignal, limit.signal);
    try {
      const response = await fetch(input, { ...init, signal });
      report(isFromServer(response));
      return response;
    } catch (error: unknown) {
      if (ownSignal?.aborted !== true) {
        report(false);
      }
      throw error;
    } finally {
      clearTimeout(timer);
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
