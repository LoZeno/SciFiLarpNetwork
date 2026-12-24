import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { Route, Routes } from 'react-router-dom';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AboutPage } from '../../src/about/AboutPage';
import { clientVersion } from '../../src/about/clientVersion';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { SignedInFrame } from '../../src/signedIn/SignedInFrame';
import { sampleServerVersion } from '../../stories/fakeApi/sirenResources';
import { stubDeviceServer, type TestServerOptions } from '../device/deviceTestServer';

const repositoryUrl = 'https://github.com/LoZeno/SciFiLarpNetwork';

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

/** The About page alone, with the web client version a test chooses. */
function renderAboutWith(version: string) {
  return render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/about']}>
          <Routes>
            <Route element={<SignedInFrame />}>
              <Route path="/about" element={<AboutPage clientVersion={version} />} />
            </Route>
          </Routes>
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
}

async function openAbout(options: TestServerOptions = { registered: true }) {
  stubDeviceServer(options);
  renderAt('/about');
  await screen.findByText('Server version');
}

function valueOf(term: string): string | null {
  return screen.getByText(term, { selector: 'dt' }).nextElementSibling?.textContent ?? null;
}

describe('About page', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('shows the product name the server reports', async () => {
    await openAbout();

    expect(valueOf('Product')).toBe('Sci-Fi LARP Network');
  });

  it("shows the web client's own version", async () => {
    await openAbout();

    expect(valueOf('Web client version')).toBe(clientVersion);
  });

  it("shows the server's version", async () => {
    await openAbout();

    expect(valueOf('Server version')).toBe(sampleServerVersion);
  });

  it('shows the copyright', async () => {
    await openAbout();

    expect(valueOf('Copyright')).toBe('© 2026 Luca "Lo Zeno" Zenari');
  });

  it('shows the licence', async () => {
    await openAbout();

    expect(valueOf('Licence')).toBe('GPL-3.0-or-later');
  });

  it('links the source code, the user guide and the licence text', async () => {
    await openAbout();

    const links = screen.getByRole('region', { name: 'Links' }).querySelectorAll('a');
    expect([...links].map((link) => `${link.textContent}=${link.getAttribute('href')}`)).toEqual([
      `Source code=${repositoryUrl}`,
      `User guide=${repositoryUrl}/wiki`,
      `Licence text=${repositoryUrl}/blob/master/LICENSE`,
    ]);
  });

  it('opens the links in a new tab without telling them where they came from', async () => {
    await openAbout();

    const links = screen.getByRole('region', { name: 'Links' }).querySelectorAll('a');
    expect(
      [...links].map((link) => `${link.getAttribute('target')} ${link.getAttribute('rel')}`),
    ).toEqual(['_blank noreferrer', '_blank noreferrer', '_blank noreferrer']);
  });

  it('says the links need the internet', async () => {
    await openAbout();

    expect(screen.queryByText('These links open pages on the internet.')).not.toBeNull();
  });

  it('opens on a device that is not registered', async () => {
    await openAbout({ registered: false });

    expect(valueOf('Server version')).toBe(sampleServerVersion);
  });

  it('warns when the web client and the server come from different releases', async () => {
    stubDeviceServer({ registered: true });
    renderAboutWith('0.2.0+abcdef1');

    expect(await screen.findByText(/come from different releases/)).not.toBeNull();
  });

  it('does not warn when the web client and the server come from the same release', async () => {
    stubDeviceServer({ registered: true });
    renderAboutWith(sampleServerVersion);
    await screen.findByText('Server version');

    expect(screen.queryByText(/come from different releases/)).toBeNull();
  });

  it('shows the version of a server older than the About page as unknown', async () => {
    stubDeviceServer({ registered: true, serverBeforeAbout: true });
    renderAt('/about');
    await screen.findByText('Server version');

    expect(valueOf('Server version')).toBe('Unknown');
  });

  it('warns that not all features may work with a server older than the About page', async () => {
    stubDeviceServer({ registered: true, serverBeforeAbout: true });
    renderAt('/about');

    expect(
      await screen.findByText(
        'The server comes from an older release than this web client. Not all features may work as expected.',
      ),
    ).not.toBeNull();
  });

  it('does not offer Retry for a server older than the About page, since it is reachable', async () => {
    stubDeviceServer({ registered: true, serverBeforeAbout: true });
    renderAt('/about');
    await screen.findByText('Server version');

    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull();
  });

  it("says when the server's information cannot be loaded", async () => {
    stubDeviceServer({
      registered: true,
      aboutError: { status: 500, code: 'errors.requestFailed' },
    });
    renderAt('/about');

    expect(await screen.findByText("The server's information could not be loaded.")).not.toBeNull();
  });

  it("still shows the web client's version when the server's information cannot be loaded", async () => {
    stubDeviceServer({
      registered: true,
      aboutError: { status: 500, code: 'errors.requestFailed' },
    });
    renderAt('/about');
    await screen.findByText("The server's information could not be loaded.");

    expect(valueOf('Web client version')).toBe(clientVersion);
  });

  it('loads the server information again on Retry', async () => {
    const requests = stubDeviceServer({
      registered: true,
      aboutError: { status: 500, code: 'errors.requestFailed' },
    });
    renderAt('/about');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await screen.findByText("The server's information could not be loaded.");

    expect(requests.filter(({ path }) => path === '/api/v1/about')).toHaveLength(2);
  });

  it('offers no language choice, because the language is fixed after sign-in', async () => {
    await openAbout();

    expect(screen.queryByRole('combobox', { name: 'Language' })).toBeNull();
  });

  it('does not link to itself', async () => {
    await openAbout();

    expect(screen.queryByRole('link', { name: 'About' })).toBeNull();
  });

  it('goes back to the screen that opened it', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [
        { networkId: 'n-default', code: 'public', name: 'Public Net', theme: 'blue' },
        { networkId: 'n-alpha', code: 'alpha', name: 'Alpha Group', theme: 'red' },
      ],
    });
    renderAt('/networks');
    fireEvent.click(await screen.findByRole('link', { name: 'About' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Back' }));

    expect(await screen.findByRole('heading', { name: 'Choose a network' })).not.toBeNull();
  });

  it('goes to network selection when it was opened directly', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [
        { networkId: 'n-default', code: 'public', name: 'Public Net', theme: 'blue' },
        { networkId: 'n-alpha', code: 'alpha', name: 'Alpha Group', theme: 'red' },
      ],
    });
    renderAt('/about');
    fireEvent.click(await screen.findByRole('button', { name: 'Back' }));

    expect(await screen.findByRole('heading', { name: 'Choose a network' })).not.toBeNull();
  });
});

describe('About link', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('is in the bar of the screens before a network is known', async () => {
    stubDeviceServer({ registered: true });
    renderAt('/networks');

    expect((await screen.findByRole('link', { name: 'About' })).getAttribute('href')).toBe(
      '/about',
    );
  });

  it("is in the network's bar while a character is signed in", async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [
        { networkId: 'n-default', code: 'public', name: 'Public Net', theme: 'blue' },
      ],
      session: { title: null, name: 'Kira', networkCode: 'public' },
    });
    renderAt('/networks/public/home');
    await screen.findByRole('button', { name: 'Sign out' });

    expect(screen.getByRole('banner').querySelector('a')?.getAttribute('href')).toBe('/about');
  });
});
