import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

const worker = { start: () => Promise.resolve(), resetHandlers: () => undefined };
const reload = vi.fn();

vi.mock('msw/browser', () => ({ setupWorker: () => worker }));

function openPage({ underServiceWorker }: { underServiceWorker: boolean }): void {
  vi.stubGlobal('navigator', {
    serviceWorker: { controller: underServiceWorker ? {} : null },
  });
  vi.stubGlobal('location', { reload });
}

describe('fakeBackend', () => {
  beforeEach(() => {
    vi.resetModules();
    reload.mockReset();
  });

  afterEach(() => vi.unstubAllGlobals());

  it('answers through the service worker that controls the page', async () => {
    openPage({ underServiceWorker: true });
    const { fakeBackend } = await import('../../stories/fakeApi/fakeBackend');

    expect(await fakeBackend()).toBe(worker);
  });

  it('loads the page again when the browser left it outside the service worker', async () => {
    openPage({ underServiceWorker: false });
    const { fakeBackend } = await import('../../stories/fakeApi/fakeBackend');

    void fakeBackend();

    await vi.waitFor(() => expect(reload).toHaveBeenCalledOnce());
  });
});
