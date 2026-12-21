import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { ConnectionStatus } from '../../src/signedIn/ConnectionStatus';

const answer = () => Promise.resolve(new Response('{}'));
const serverError = () => Promise.resolve(new Response('{}', { status: 500 }));
const noAnswer = () => Promise.reject(new TypeError('Failed to fetch'));

const silence: typeof fetch = (_input, init) =>
  new Promise((_resolve, reject) => {
    init?.signal?.addEventListener('abort', () => reject(new Error('Aborted')));
  });

const server = vi.fn<typeof fetch>();

function endTimeoutsWithFakeTimers() {
  vi.spyOn(AbortSignal, 'timeout').mockImplementation((milliseconds) => {
    const controller = new AbortController();
    setTimeout(() => controller.abort(), milliseconds);
    return controller.signal;
  });
}

async function pass(milliseconds: number) {
  await act(async () => {
    await vi.advanceTimersByTimeAsync(milliseconds);
  });
}

function show() {
  render(
    <LocaleProvider>
      <ConnectionStatus />
    </LocaleProvider>,
  );
}

function shownText() {
  return document.querySelector('.connection-status')?.textContent;
}

function goOffline() {
  act(() => {
    window.dispatchEvent(new Event('offline'));
  });
}

describe('Connection status (SPEC-58)', () => {
  beforeEach(async () => {
    window.localStorage.clear();
    vi.useFakeTimers();
    server.mockReset().mockImplementation(answer);
    vi.stubGlobal('fetch', server);
  });

  afterEach(async () => {
    server.mockImplementation(answer);
    window.dispatchEvent(new Event('online'));
    await pass(0);
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('starts as connected', () => {
    show();

    expect(screen.getByText('Connected')).toBeDefined();
  });

  it('asks the server every 30 seconds while connected', async () => {
    show();
    await pass(60_000);

    expect(server).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['en', 'No connection'],
    ['it', 'Nessuna connessione'],
  ])('says when the server gives no answer (%s)', async (locale, text) => {
    window.localStorage.setItem('scifi-larp-network.locale', locale);
    server.mockImplementation(noAnswer);
    show();
    await pass(30_000);

    expect(shownText()).toBe(text);
  });

  it('says when a question to the server stays unanswered for 8 seconds', async () => {
    endTimeoutsWithFakeTimers();
    server.mockImplementation(silence);
    show();
    await pass(38_000);

    expect(shownText()).toBe('No connection');
  });

  it('counts an error answer as connected', async () => {
    server.mockImplementation(serverError);
    show();
    await pass(30_000);

    expect(shownText()).toBe('Connected');
  });

  it('says when the browser is offline', () => {
    show();
    goOffline();

    expect(shownText()).toBe('No connection');
  });

  it('asks every 10 seconds while there is no connection', async () => {
    server.mockImplementation(noAnswer);
    show();
    goOffline();
    await pass(20_000);

    expect(server).toHaveBeenCalledTimes(2);
  });

  it('says when the server answers again', async () => {
    show();
    goOffline();
    await pass(10_000);

    expect(shownText()).toBe('Connected');
  });

  it('asks nothing while the page is hidden', async () => {
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    show();
    await pass(60_000);

    expect(server).not.toHaveBeenCalled();
  });
});
