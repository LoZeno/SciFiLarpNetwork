import { cleanup, render, screen } from '@testing-library/react';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { deviceRegistrationPath } from '../../src/device/deviceApi';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { contactsFeature, FakeContacts, sampleContact } from '../../stories/fakeApi/fakeContacts';
import {
  stubDeviceServer,
  type TestNetwork,
  type TestServerOptions,
} from '../device/deviceTestServer';

const publicNet: TestNetwork = {
  networkId: 'n-public',
  code: 'public',
  name: 'Public Net',
  theme: 'blue',
};
const alphaGroup: TestNetwork = {
  networkId: 'n-alpha',
  code: 'alpha',
  name: 'Alpha Group',
  theme: 'red',
};
const signedIn = { title: 'Captain', name: 'Kira', networkCode: 'alpha' };
const serverError = { status: 500, code: 'errors.requestFailed' };

interface PageCase {
  readonly page: string;
  readonly path: string;
  readonly server: TestServerOptions;
  readonly shows: string;
}

const pages: readonly PageCase[] = [
  {
    page: 'network selection',
    path: '/networks',
    server: { registered: true, deviceNetworks: [publicNet, alphaGroup] },
    shows: 'Alpha Group',
  },
  {
    page: 'network selection without networks',
    path: '/networks',
    server: { registered: true, deviceNetworks: [] },
    shows: 'Open the registration screen',
  },
  {
    page: 'network sign-in',
    path: '/networks/alpha/sign-in',
    server: { registered: true, deviceNetworks: [publicNet, alphaGroup] },
    shows: 'Choose another network',
  },
  {
    page: 'network sign-in that could not open the network',
    path: '/networks/alpha/sign-in',
    server: {
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: serverError,
    },
    shows: 'Retry',
  },
  {
    page: 'network sign-in of an unknown network',
    path: '/networks/unknown/sign-in',
    server: { registered: true, deviceNetworks: [publicNet, alphaGroup] },
    shows: 'Network not found',
  },
  {
    page: 'character home',
    path: '/networks/alpha/home',
    server: { registered: true, deviceNetworks: [alphaGroup], session: signedIn },
    shows: 'Captain Kira',
  },
  {
    page: 'character home whose session could not be read',
    path: '/networks/alpha/home',
    server: { registered: true, deviceNetworks: [alphaGroup], sessionError: serverError },
    shows: 'Retry',
  },
  {
    page: 'contacts',
    path: '/networks/alpha/contacts',
    server: {
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, features: [contactsFeature] },
      contacts: new FakeContacts([sampleContact()]),
    },
    shows: 'Vex',
  },
  {
    page: 'contacts without an inbox',
    path: '/networks/alpha/contacts',
    server: { registered: true, deviceNetworks: [alphaGroup], session: signedIn },
    shows: 'This character has no inbox on this network.',
  },
];

function renderAt(path: string) {
  return render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={[path]}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
}

async function open({ path, server, shows }: PageCase) {
  stubDeviceServer(server);
  renderAt(path);
  await screen.findByText(shows);
}

function textsOutsideFrames(): string[] {
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  const outside: string[] = [];
  for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
    const text = node.textContent?.trim() ?? '';
    if (text !== '' && node.parentElement?.closest('.hud-frame') == null) {
      outside.push(text);
    }
  }
  return outside;
}

function themeAround(text: string): string | undefined {
  return screen.getByText(text).closest<HTMLElement>('[data-theme]')?.dataset.theme;
}

describe('player page look', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it.each(pages)('puts every text of $page inside a frame', async (page) => {
    await open(page);

    expect(textsOutsideFrames()).toEqual([]);
  });

  it.each([
    ['network sign-in', pages[2]],
    ['a network sign-in that could not open the network', pages[3]],
    ['character home', pages[5]],
    ['a character home whose session could not be read', pages[6]],
    ['contacts', pages[7]],
  ] as const)('shows %s in the network’s theme', async (_name, page) => {
    await open(page!);

    expect(themeAround(page!.shows)).toBe('red');
  });

  it.each([
    ['network selection', pages[0], 'Choose a network'],
    ['an unknown network', pages[4], 'Network not found'],
  ] as const)('shows %s in Blue', async (_name, page, text) => {
    await open(page!);

    expect(themeAround(text)).toBeUndefined();
  });

  it('shows device registration in Blue', async () => {
    stubDeviceServer({ registered: false });
    renderAt(deviceRegistrationPath);
    const heading = await screen.findByRole('heading', { level: 1 });

    expect(heading.closest('[data-theme]')).toBeNull();
  });

  it('gives a network whose theme the client does not know the Blue theme', async () => {
    await open({
      page: 'network sign-in',
      path: '/networks/alpha/sign-in',
      server: { registered: true, deviceNetworks: [{ ...alphaGroup, theme: 'teal' }] },
      shows: 'Alpha Group',
    });

    expect(themeAround('Alpha Group')).toBe('blue');
  });
});
