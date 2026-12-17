import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { stubDeviceServer, type TestNetwork } from '../device/deviceTestServer';

const alphaGroup: TestNetwork = {
  networkId: 'n-alpha',
  code: 'alpha',
  name: 'Alpha Group',
  theme: 'red',
};
const signedIn = { title: 'Captain', name: 'Kira', networkCode: 'alpha' };

function renderAt(path: string) {
  return render(
    <LocaleProvider>
      <MemoryRouter initialEntries={[path]}>
        <AppRouter />
      </MemoryRouter>
    </LocaleProvider>,
  );
}

describe('Character home before WEBFORM-38', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it("shows the signed-in character's title and name", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('shows only the name of a character without a title', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, title: null },
    });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Kira' })).toBeDefined();
  });

  it("is shown in the network's look", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Alpha Group' })).toBeDefined();
  });

  it('says the home is not ready yet', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(await screen.findByText('The character home is not ready yet.')).toBeDefined();
  });

  it('says the home is not ready yet in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');

    expect(
      await screen.findByText('La home del personaggio non è ancora disponibile.'),
    ).toBeDefined();
  });

  it('goes back to sign-in when the session belongs to another network', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      session: { ...signedIn, networkCode: 'public' },
    });
    renderAt('/networks/alpha/home');

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });

  it('offers no language choice after sign-in', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup], session: signedIn });
    renderAt('/networks/alpha/home');
    await screen.findByRole('heading', { name: 'Captain Kira' });

    expect(screen.queryByRole('combobox', { name: 'Language' })).toBeNull();
  });

  it('offers no language choice when the networks could not be read', async () => {
    stubDeviceServer({
      registered: true,
      deviceError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');
    await screen.findByRole('button', { name: 'Retry' });

    expect(screen.queryByRole('combobox', { name: 'Language' })).toBeNull();
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('offers Retry when the session could not be read', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      sessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');

    expect(await screen.findByRole('button', { name: 'Retry' })).toBeDefined();
  });

  it('reads the session again on Retry', async () => {
    const requests = stubDeviceServer({
      registered: true,
      deviceNetworks: [alphaGroup],
      sessionError: { status: 503, code: 'errors.serviceUnavailable' },
    });
    renderAt('/networks/alpha/home');
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
    await screen.findByRole('button', { name: 'Retry' });

    expect(
      requests.filter((request) => request.path === '/api/v1/device/character-session'),
    ).toHaveLength(2);
  });
});
