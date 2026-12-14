import type { HttpHandler } from 'msw/http';

/** What the stories need from MSW: `msw/browser`'s worker in Storybook, `msw/node`'s server in Vitest. */
export interface FakeBackend {
  resetHandlers(...handlers: HttpHandler[]): void;
}

let backend: Promise<FakeBackend> | null = null;

/** Makes the stories answer through `next`; the story render test passes its `msw/node` server. */
export function setFakeBackend(next: FakeBackend): void {
  backend = Promise.resolve(next);
}

/** Returns the fake backend, starting MSW's service worker on first use in the browser. */
export function fakeBackend(): Promise<FakeBackend> {
  backend ??= startServiceWorker();
  return backend;
}

async function startServiceWorker(): Promise<FakeBackend> {
  const { setupWorker } = await import('msw/browser');
  const worker = setupWorker();
  await worker.start({
    serviceWorker: { url: 'mockServiceWorker.js' },
    onUnhandledFrame: 'bypass',
    quiet: true,
  });
  return worker;
}
