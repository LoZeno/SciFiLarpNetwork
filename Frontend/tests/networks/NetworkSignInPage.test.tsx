import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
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
      <MemoryRouter initialEntries={[path]}>
        <AppRouter />
      </MemoryRouter>
    </LocaleProvider>,
  );
}

describe('Network sign-in address before SPEC-43', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it("shows the network's name", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByRole('heading', { name: 'Alpha Group' })).toBeDefined();
  });

  it('says sign-in is not ready yet', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByText('Sign-in is not ready yet.')).toBeDefined();
  });

  it("runs the server's device check for the network", async () => {
    const requests = stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
    });
    renderAt('/networks/alpha/sign-in');
    await screen.findByText('Sign-in is not ready yet.');

    expect(requests.map((request) => request.path)).toContain('/api/v1/device/networks/n-alpha');
  });

  it('shows the refusal when the server refuses the network', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: { status: 403, code: 'errors.deviceNetworkNotAllowed' },
    });
    renderAt('/networks/alpha/sign-in');

    expect((await screen.findByRole('alert')).textContent).toContain(
      'This device cannot open this network.',
    );
  });

  it("refuses a network code that is not on the device's list", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/beta/sign-in');

    expect((await screen.findByRole('alert')).textContent).toContain(
      'This device cannot open this network.',
    );
  });

  it('links a single-network device on a wrong address back to network selection', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup] });
    renderAt('/networks/beta/sign-in');

    expect(
      (await screen.findByRole('link', { name: 'Choose another network' })).getAttribute('href'),
    ).toBe('/networks');
  });

  it('offers no Retry when the device cannot open the network', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/beta/sign-in');
    await screen.findByRole('alert');

    expect(screen.queryByRole('button', { name: 'Retry' })).toBeNull();
  });

  it('says a device with no enabled networks has none open', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [] });
    renderAt('/networks/alpha/sign-in');

    expect(
      await screen.findByText('This device has no open networks. Ask an organizer.'),
    ).toBeDefined();
  });

  it('offers Retry when the network could not be checked', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByRole('button', { name: 'Retry' })).toBeDefined();
  });

  it('opens the network on Retry after a failed check', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: { status: 503, code: 'errors.serviceUnavailable' },
      openNetworkFailures: 1,
    });
    renderAt('/networks/alpha/sign-in');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));

    expect(await screen.findByText('Sign-in is not ready yet.')).toBeDefined();
  });

  it('checks the network once more on Retry after a failed check', async () => {
    const requests = stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: { status: 503, code: 'errors.serviceUnavailable' },
      openNetworkFailures: 1,
    });
    renderAt('/networks/alpha/sign-in');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await screen.findByText('Sign-in is not ready yet.');

    expect(
      requests.filter((request) => request.path === '/api/v1/device/networks/n-alpha'),
    ).toHaveLength(2);
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('links back to network selection on a device with several networks', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');

    expect(
      (await screen.findByRole('link', { name: 'Choose another network' })).getAttribute('href'),
    ).toBe('/networks');
  });

  it('offers no other network on a single-network device', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup] });
    renderAt('/networks/alpha/sign-in');
    await screen.findByText('Sign-in is not ready yet.');

    expect(screen.queryByRole('link', { name: 'Choose another network' })).toBeNull();
  });

  it('shows the uploaded background image', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [
        publicNet,
        { ...alphaGroup, backgroundImageUrl: '/api/v1/device/networks/n-alpha/background-image' },
      ],
    });
    renderAt('/networks/alpha/sign-in');
    await screen.findByText('Sign-in is not ready yet.');

    expect(screen.getByTestId('network-background').style.backgroundImage).toBe(
      'url("/api/v1/device/networks/n-alpha/background-image")',
    );
  });

  it("shows the theme's background when there is no uploaded image", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');
    await screen.findByText('Sign-in is not ready yet.');

    expect(screen.getByTestId('network-background').style.backgroundImage).toMatch(/red\.svg/);
  });

  it('says sign-in is not ready yet in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByText("L'accesso non è ancora disponibile.")).toBeDefined();
  });
});
