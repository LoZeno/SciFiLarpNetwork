import { renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchWithin, useIsConnected } from '../../src/api/connection';
import { sirenMediaType } from '../../src/api/siren';
import { silentServer } from '../signedIn/openSignedIn';

const answer = () => Promise.resolve(new Response('{}'));
const server = vi.fn<typeof fetch>();
const { timeout, any } = AbortSignal;

function isConnected(): boolean {
  return renderHook(() => useIsConnected()).result.current;
}

/** Older browsers have neither: Safari lacks `AbortSignal.timeout` before 16 and `AbortSignal.any` before 17.4. */
function removeNewerSignals() {
  Reflect.deleteProperty(AbortSignal, 'timeout');
  Reflect.deleteProperty(AbortSignal, 'any');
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
    Object.assign(AbortSignal, { timeout, any });
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('get an answer in older browsers', async () => {
    removeNewerSignals();

    expect((await fetchWithin(1000)('/api')).ok).toBe(true);
  });

  it('give up after their limit in older browsers', async () => {
    removeNewerSignals();
    vi.useFakeTimers();
    server.mockImplementation(silentServer);
    const request = fetchWithin(1000)('/api');
    const outcome = expect(request).rejects.toThrow();
    await vi.advanceTimersByTimeAsync(1000);

    await outcome;
  });

  it('let an answer that has started finish after their limit', async () => {
    vi.useFakeTimers();
    removeNewerSignals();
    server.mockImplementation(slowBody(2000));
    const response = await fetchWithin(1000)('/api');
    const body = response.text();
    await vi.advanceTimersByTimeAsync(2000);

    expect(await body).toBe('{}');
  });

  it('that the caller can cancel get their answer in older browsers', async () => {
    removeNewerSignals();
    const caller = new AbortController();

    expect((await fetchWithin(1000)('/api', { signal: caller.signal })).ok).toBe(true);
  });

  it('stop when the caller cancels them, in older browsers too', async () => {
    removeNewerSignals();
    server.mockImplementation(silentServer);
    const caller = new AbortController();
    const request = fetchWithin(60_000)('/api', { signal: caller.signal });
    caller.abort();

    await expect(request).rejects.toThrow();
  });

  it("count a proxy's error page as no answer from the server", async () => {
    server.mockResolvedValue(
      new Response('Bad Gateway', { status: 502, headers: { 'Content-Type': 'text/plain' } }),
    );
    await fetchWithin(1000)('/api');

    expect(isConnected()).toBe(false);
  });

  it("count the server's own error answer as an answer", async () => {
    server.mockResolvedValue(
      new Response('{}', { status: 500, headers: { 'Content-Type': sirenMediaType } }),
    );
    await fetchWithin(1000)('/api');

    expect(isConnected()).toBe(true);
  });

  it('stay connected when the caller cancels them, in older browsers too', async () => {
    removeNewerSignals();
    server.mockImplementation(silentServer);
    const caller = new AbortController();
    const request = fetchWithin(60_000)('/api', { signal: caller.signal });
    caller.abort();
    await request.catch(() => undefined);

    expect(isConnected()).toBe(true);
  });
});
