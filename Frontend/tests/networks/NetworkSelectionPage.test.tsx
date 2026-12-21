import { cleanup, fireEvent, render, screen, within } from '@testing-library/react';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { stubDeviceServer, type TestNetwork } from '../device/deviceTestServer';

const publicNet: TestNetwork = {
  networkId: 'n-default',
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

function renderAt(path: string) {
  return render(
    <LocaleProvider>
      <DataMemoryRouter initialEntries={[path]}>
        <AppRouter />
      </DataMemoryRouter>
    </LocaleProvider>,
  );
}

async function tileOf(name: string): Promise<HTMLAnchorElement> {
  return (await screen.findByText(name)).closest('a')!;
}

describe('Network selection', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it("lists the device's networks in the server's order", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');
    await screen.findByText('Alpha Group');

    expect(
      within(screen.getByRole('main'))
        .getAllByRole('link')
        .map((link) => link.textContent),
    ).toEqual(['Public Net', 'Alpha Group']);
  });

  it('offers the language choice', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');
    await screen.findByText('Alpha Group');

    expect(screen.queryByRole('combobox', { name: 'Language' })).not.toBeNull();
  });

  it("links each network to its sign-in address, by the network's code", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');

    expect((await tileOf('Alpha Group')).getAttribute('href')).toBe('/networks/alpha/sign-in');
  });

  it("fills a network without an uploaded image with its theme's background", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');

    const background = (await tileOf('Alpha Group')).querySelector<HTMLElement>(
      '[data-testid="network-background"]',
    );
    expect(background?.style.backgroundImage).toMatch(/red\.svg/);
  });

  it('fills a network with its uploaded background image', async () => {
    const withImage = {
      ...alphaGroup,
      backgroundImageUrl: '/api/v1/device/networks/n-alpha/background-image',
    };
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, withImage] });
    renderAt('/networks');

    const background = (await tileOf('Alpha Group')).querySelector<HTMLElement>(
      '[data-testid="network-background"]',
    );
    expect(background?.style.backgroundImage).toBe(
      'url("/api/v1/device/networks/n-alpha/background-image")',
    );
  });

  it.each(['https://elsewhere.example/picture.png', '/not-the-api/picture.png'])(
    "uses the theme's background instead of a picture outside the API: %s",
    async (href) => {
      stubDeviceServer({
        registered: true,
        deviceNetworks: [publicNet, { ...alphaGroup, backgroundImageUrl: href }],
      });
      renderAt('/networks');

      const background = (await tileOf('Alpha Group')).querySelector<HTMLElement>(
        '[data-testid="network-background"]',
      );
      expect(background?.style.backgroundImage).toMatch(/red\.svg/);
    },
  );

  it('resolves a relative picture address against the API', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, { ...alphaGroup, backgroundImageUrl: 'v1/pictures/alpha' }],
    });
    renderAt('/networks');

    const background = (await tileOf('Alpha Group')).querySelector<HTMLElement>(
      '[data-testid="network-background"]',
    );
    expect(background?.style.backgroundImage).toBe('url("/api/v1/pictures/alpha")');
  });

  it("gives each tile's link its own network's theme", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');
    await screen.findByText('Alpha Group');

    expect(
      within(screen.getByRole('main'))
        .getAllByRole('link')
        .map((link) => link.dataset.theme),
    ).toEqual(['blue', 'red']);
  });

  it('gives a tile whose theme the client does not know the Blue theme', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, { ...alphaGroup, theme: 'teal' }],
    });
    renderAt('/networks');

    expect((await tileOf('Alpha Group')).dataset.theme).toBe('blue');
  });

  it('keeps the page around the tiles in Blue', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');

    const tile = await tileOf('Alpha Group');
    expect(tile.parentElement?.closest('[data-theme]')).toBeNull();
  });

  it('opens the only network of a single-network device directly', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup] });
    renderAt('/networks');

    expect(await screen.findByRole('button', { name: 'Scan access card' })).toBeDefined();
  });

  it('says so when the device has no enabled networks left', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [] });
    renderAt('/networks');

    expect(
      await screen.findByText('This device has no open networks. Ask an organizer.'),
    ).toBeDefined();
  });

  it('links a device with no enabled networks to the registration screen', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [] });
    renderAt('/networks');

    expect(
      (await screen.findByRole('link', { name: 'Open the registration screen' })).getAttribute(
        'href',
      ),
    ).toBe('/device-registration');
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });
    renderAt('/networks');

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('shows why the networks could not be loaded', async () => {
    stubDeviceServer({
      registered: true,
      deviceError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks');

    expect((await screen.findByRole('alert')).textContent).toContain(
      'The service is temporarily unavailable',
    );
  });

  it('loads the networks again on Retry', async () => {
    const requests = stubDeviceServer({
      registered: true,
      deviceError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await screen.findByRole('button', { name: 'Retry' });

    expect(requests.filter((request) => request.path === '/api/v1/device')).toHaveLength(2);
  });

  it('shows the screen in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks');

    expect(await screen.findByRole('heading', { name: 'Scegli una rete' })).toBeDefined();
  });

  it.each(['/', '/unknown-page'])('opens network selection from %s', async (path) => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt(path);

    expect(await screen.findByRole('heading', { name: 'Choose a network' })).toBeDefined();
  });

  it('keeps the API browser at its own address', async () => {
    stubDeviceServer({ registered: true });
    renderAt('/api-browser');

    expect(await screen.findByText('API connection established')).toBeDefined();
  });
});
