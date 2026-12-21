import { act, fireEvent, render, screen } from '@testing-library/react';
import { useNavigate, type NavigateFunction } from 'react-router-dom';
import { vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { contactsFeature, FakeContacts, sampleContact } from '../../stories/fakeApi/fakeContacts';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type TestServerOptions } from '../device/deviceTestServer';

export const homePath = '/networks/public/home';
export const contactsPagePath = '/networks/public/contacts';

const publicNet = { networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' };

export function signedInServer(options: Partial<TestServerOptions> = {}): TestServerOptions {
  return {
    registered: true,
    deviceNetworks: [publicNet],
    session: {
      title: 'Captain',
      name: 'Kira',
      networkCode: 'public',
      inboxAddress: '#kira@public',
      features: [contactsFeature],
    },
    contacts: new FakeContacts([sampleContact()]),
    ...options,
  };
}

let navigate: NavigateFunction;

function HistoryKeys() {
  navigate = useNavigate();
  return null;
}

/** Stands in for the browser's Back (`-1`) and Forward (`1`). */
export function goInHistory(steps: number) {
  act(() => {
    void navigate(steps);
  });
}

/** Opens the application at `path`. */
export function openApp(path: string, options: Partial<TestServerOptions> = {}) {
  const requests = stubDeviceServer(signedInServer(options));
  render(
    <LocaleProvider>
      <DataMemoryRouter initialEntries={[path]}>
        <AppRouter />
        <HistoryKeys />
      </DataMemoryRouter>
    </LocaleProvider>,
  );
  return requests;
}

export async function openHome(options: Partial<TestServerOptions> = {}) {
  const requests = openApp(homePath, options);
  await screen.findByRole('heading', { name: 'Captain Kira' });
  return requests;
}

export async function openContacts(options: Partial<TestServerOptions> = {}) {
  const requests = openApp(contactsPagePath, options);
  await screen.findByRole('button', { name: 'Add contact' });
  return requests;
}

export async function press(name: string | RegExp) {
  fireEvent.click(await screen.findByRole('button', { name }));
}

export function pressEscape() {
  fireEvent.keyDown(document.body, { key: 'Escape' });
}

export function navigationButton() {
  return screen.getByRole('button', { name: 'Navigation' });
}

export function isPaneOpen(): boolean {
  return navigationButton().getAttribute('aria-expanded') === 'true';
}

export function openPane() {
  fireEvent.click(navigationButton());
}

/** Chooses an area from the open pane. */
export function chooseArea(name: string) {
  const pane = screen.getByRole('navigation', { name: 'Navigation' });
  const area = [...pane.querySelectorAll('a')].find((link) => link.textContent === name);
  fireEvent.click(area!);
}

/** A whole press, as a browser reports it: the page may change between its start and its click. */
export function pressOn(element: Element, pointerType: 'touch' | 'mouse' = 'touch') {
  fireEvent.pointerDown(element, { pointerType });
  if (fireEvent.mouseDown(element, { detail: 1 }) && element instanceof HTMLElement) {
    act(() => element.focus());
  }
  fireEvent.click(element, { detail: 1 });
}

/** Holds back the answers to `method` requests whose address contains `part`; returns what lets them through. */
export function holdBack(method: string, part: string): () => void {
  const answer = globalThis.fetch;
  let release: () => void = () => undefined;
  const released = new Promise<void>((resolve) => {
    release = resolve;
  });
  vi.stubGlobal('fetch', async (...[input, init]: Parameters<typeof fetch>) => {
    const address = input instanceof Request ? input.url : String(input);
    if ((init?.method ?? 'GET') === method && address.includes(part)) {
      await released;
    }
    return answer(input, init);
  });
  return release;
}

/** A server that never answers: a request ends only when its time is up. */
export const silentServer: typeof fetch = (_input, init) =>
  new Promise((_resolve, reject) => {
    init?.signal?.addEventListener('abort', () => reject(new Error('Aborted')));
  });

/** Ends the time of each request `after` its own limit in milliseconds. */
export function stubRequestTimeouts(after: (limit: number) => number = (limit) => limit) {
  return vi.spyOn(AbortSignal, 'timeout').mockImplementation((limit) => {
    const controller = new AbortController();
    setTimeout(() => controller.abort(), after(limit));
    return controller.signal;
  });
}

export function focusedText(): string {
  return document.activeElement?.textContent ?? '';
}

/** Stands in for the browser's animations, which jsdom lacks: each one lasts until the test ends it. */
export function stubAnimations({ reducedMotion = false } = {}) {
  let running: (() => void)[] = [];
  const animate = vi.fn(() => {
    let finish: () => void = () => undefined;
    const finished = new Promise<void>((resolve) => {
      finish = resolve;
    });
    running.push(finish);
    return { finished, cancel: () => undefined };
  });
  vi.stubGlobal('matchMedia', () => ({ matches: reducedMotion }));
  Object.defineProperty(Element.prototype, 'animate', { configurable: true, value: animate });
  return {
    animate,
    finishAll: () => {
      running.forEach((finish) => finish());
      running = [];
    },
  };
}

export function removeAnimations() {
  Reflect.deleteProperty(Element.prototype, 'animate');
}

/** Lets answered requests and ended animations take effect. */
export async function settle() {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 20));
  });
}
