import { renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchWithin, useIsConnected } from '../../src/api/connection';
import { silentServer } from '../signedIn/openSignedIn';

const answer = () => Promise.resolve(new Response('{}'));
const server = vi.fn<typeof fetch>();
const timeout = AbortSignal.timeout;

function isConnected(): boolean {
  return renderHook(() => useIsConnected()).result.current;
}

/** Older browsers, such as Safari 15, have no `AbortSignal.timeout`. */
function removeTimeoutSignal() {
  Reflect.deleteProperty(AbortSignal, 'timeout');
}

/** An answer whose body arrives `after` milliseconds; like a browser's, it stops when the request's signal aborts. */
function slowBody(after: number): typeof fetch {
  return (_input, init) =>
    Promise.resolve(
      new Response(
        new ReadableStream({
          start(body) {
            init?.signal?.addEventListener('abort', () => body.error(init.signal?.reason));
            setTimeout(() => {
              body.enqueue(new TextEncoder().encode('{}'));
              body.close();
            }, after);
          },
        }),
      ),
    );
}

describe('Requests with a time limit (SPEC-58)', () => {
  beforeEach(async () => {
    server.mockReset().mockImplementation(answer);
    vi.stubGlobal('fetch', server);
    await fetchWithin(1000)('/api');
  });

  afterEach(() => {
    AbortSignal.timeout = timeout;
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('get an answer in browsers without AbortSignal.timeout', async () => {
    removeTimeoutSignal();

    expect((await fetchWithin(1000)('/api')).ok).toBe(true);
  });

  it('give up after their limit in browsers without AbortSignal.timeout', async () => {
    removeTimeoutSignal();
    vi.useFakeTimers();
    server.mockImplementation(silentServer);
    const request = fetchWithin(1000)('/api');
    const outcome = expect(request).rejects.toThrow();
    await vi.advanceTimersByTimeAsync(1000);

    await outcome;
  });

  it('let an answer that has started finish after their limit', async () => {
    vi.useFakeTimers();
    removeTimeoutSignal();
    server.mockImplementation(slowBody(2000));
    const response = await fetchWithin(1000)('/api');
    const body = response.text();
    await vi.advanceTimersByTimeAsync(2000);

    expect(await body).toBe('{}');
  });

  it('stop when the caller cancels them', async () => {
    server.mockImplementation(silentServer);
    const caller = new AbortController();
    const request = fetchWithin(60_000)('/api', { signal: caller.signal });
    caller.abort();

    await expect(request).rejects.toThrow();
  });

  it('stay connected when the caller cancels them', async () => {
    server.mockImplementation(silentServer);
    const caller = new AbortController();
    const request = fetchWithin(60_000)('/api', { signal: caller.signal });
    caller.abort();
    await request.catch(() => undefined);

    expect(isConnected()).toBe(true);
  });
});
