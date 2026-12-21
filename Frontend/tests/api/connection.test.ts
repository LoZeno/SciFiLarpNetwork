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
