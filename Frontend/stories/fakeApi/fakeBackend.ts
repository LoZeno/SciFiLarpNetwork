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
  if (navigator.serviceWorker.controller === null) {
    return reloadUnderServiceWorker();
  }
  return worker;
}

/**
 * Opening a story from the sidebar right after a story at its own address can load the page while MSW's previous
 * worker is being removed. The browser then keeps the worker but leaves this page outside it, so requests would
 * reach the real server. A page gets its worker when it loads, so load it again.
 */
function reloadUnderServiceWorker(): Promise<never> {
  location.reload();
  return new Promise<never>(() => undefined);
}
