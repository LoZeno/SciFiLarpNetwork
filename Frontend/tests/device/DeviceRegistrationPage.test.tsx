import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { DeviceRegistrationPage } from '../../src/device/DeviceRegistrationPage';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { networkTheme } from '../../src/themes/networkThemes';
import { stubDeviceServer, type RecordedRequest, type TestServerOptions } from './deviceTestServer';

function renderPage() {
  return render(
    <LocaleProvider>
      <MemoryRouter initialEntries={['/device-registration']}>
        <Routes>
          <Route path="/device-registration" element={<DeviceRegistrationPage />} />
          <Route path="/" element={<p>Home page</p>} />
        </Routes>
      </MemoryRouter>
    </LocaleProvider>,
  );
}

async function openSignedIn(options: TestServerOptions = {}): Promise<RecordedRequest[]> {
  const requests = stubDeviceServer(options);
  renderPage();
  await signInAsync();
  return requests;
}

async function signInAsync() {
  fireEvent.change(await screen.findByLabelText('Administrator account'), {
    target: { value: 'organizer' },
  });
  fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'secret-password-1' } });
  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
}

function networkButtons(): HTMLButtonElement[] {
  return screen
    .getAllByRole('button')
    .filter((button): button is HTMLButtonElement => button.classList.contains('network-choice'));
}

function signOutCount(requests: readonly RecordedRequest[]): number {
  return requests.filter(
    (request) => request.method === 'DELETE' && request.path === '/api/v1/admin/session',
  ).length;
}

describe('Device registration screen', () => {
  beforeEach(() => {
    window.localStorage.clear();
    window.sessionStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('asks for an administrator sign-in first', async () => {
    stubDeviceServer();

    renderPage();

    expect(
      await screen.findByText('An administrator must sign in to register this device.'),
    ).toBeDefined();
  });

  it('does not ask the browser to save the administrator sign-in', async () => {
    stubDeviceServer();
    renderPage();

    const account = await screen.findByLabelText('Administrator account');

    expect({
      account: account.getAttribute('autocomplete'),
      password: screen.getByLabelText('Password').getAttribute('autocomplete'),
    }).toEqual({ account: 'off', password: 'new-password' });
  });

  it('shows one button per network in the server order', async () => {
    await openSignedIn();

    await screen.findByLabelText('Device name');

    expect(networkButtons().map((button) => button.textContent)).toEqual([
      '✓Public Net',
      'Alpha Group',
      'Beta Group',
    ]);
  });

  it('fills each network button with its theme colour', async () => {
    await openSignedIn();
    await screen.findByLabelText('Device name');

    const colours = networkButtons().map((button) => button.style.backgroundColor);

    expect(colours).toEqual(
      ['blue', 'red', 'green'].map((theme) => {
        const probe = document.createElement('span');
        probe.style.backgroundColor = networkTheme(theme).base;
        return probe.style.backgroundColor;
      }),
    );
  });

  it('selects the default network for a new device', async () => {
    await openSignedIn();
    await screen.findByLabelText('Device name');

    expect(networkButtons().map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'true',
      'false',
      'false',
    ]);
  });

  it('lets the administrator select several networks', async () => {
    await openSignedIn();
    await screen.findByLabelText('Device name');

    fireEvent.click(screen.getByRole('button', { name: 'Alpha Group' }));
    fireEvent.click(screen.getByRole('button', { name: 'Beta Group' }));

    expect(networkButtons().map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'true',
      'true',
      'true',
    ]);
  });

  it('keeps Register off when no network is selected', async () => {
    await openSignedIn();
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Public Net' }));

    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Register' }).disabled).toBe(true);
  });

  it('keeps Register off until the device has a name', async () => {
    await openSignedIn();
    await screen.findByLabelText('Device name');

    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Register' }).disabled).toBe(true);
  });

  it('shows the hint with the default network name', async () => {
    await openSignedIn();

    expect(
      await screen.findByText(
        "Public terminals should all have the Public Net network selected, a group's internal devices should only have the group's network selected, and a group's public interface devices should have the Public Net network and the group's network selected.",
      ),
    ).toBeDefined();
  });

  it('shows the hint without a default network', async () => {
    await openSignedIn({ defaultNetworkName: null });

    expect(
      await screen.findByText(
        "Public terminals should all have the default network selected, a group's internal devices should only have the group's network selected, and a group's public interface devices should have the default network and the group's network selected.",
      ),
    ).toBeDefined();
  });

  it('warns that no default network is set', async () => {
    await openSignedIn({ defaultNetworkName: null });

    expect(await screen.findByText('No default network is set.')).toBeDefined();
  });

  it('says when no networks are enabled', async () => {
    await openSignedIn({ networks: [] });

    expect(
      await screen.findByText('No networks are enabled. Enable one in the Management app.'),
    ).toBeDefined();
  });

  it('shows the hint in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer();
    renderPage();
    fireEvent.change(await screen.findByLabelText('Account amministratore'), {
      target: { value: 'organizer' },
    });
    fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'secret-password-1' } });
    fireEvent.click(screen.getByRole('button', { name: 'Accedi' }));

    expect(
      await screen.findByText(
        'Tutti i terminali pubblici devono avere selezionata la rete Public Net, i dispositivi interni di un gruppo devono avere selezionata solo la rete del gruppo, e i dispositivi pubblici di un gruppo devono avere selezionate la rete Public Net e quella del gruppo.',
      ),
    ).toBeDefined();
  });

  it('says when this device made too many sign-in attempts', async () => {
    await openSignedIn({ signInError: { status: 429, code: 'errors.tooManySignInAttempts' } });

    expect(
      await screen.findByText(
        'Too many sign-in attempts from this device. Wait a minute and try again.',
      ),
    ).toBeDefined();
  });

  it('refuses a reader account', async () => {
    await openSignedIn({ role: 'reader' });

    expect(await screen.findByText('Only administrators can register devices.')).toBeDefined();
  });

  it('signs a reader out at once', async () => {
    const requests = await openSignedIn({ role: 'reader' });
    await screen.findByText('Only administrators can register devices.');

    expect(signOutCount(requests)).toBe(1);
  });

  it('keeps the administrator token out of browser storage', async () => {
    await openSignedIn();
    await screen.findByLabelText('Device name');

    expect(JSON.stringify({ ...window.localStorage, ...window.sessionStorage })).not.toContain(
      'test-token',
    );
  });

  it('registers the device with its name and selected networks', async () => {
    const requests = await openSignedIn();
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Beta Group' }));

    fireEvent.click(screen.getByRole('button', { name: 'Register' }));
    await screen.findByText('Device registered.');

    expect(
      requests.find(
        (request) => request.method === 'POST' && request.path === '/api/v1/device/registration',
      )?.body,
    ).toEqual({
      name: 'Lab terminal',
      networkIds: ['n-default', 'n-beta'],
    });
  });

  it('signs out after registering', async () => {
    const requests = await openSignedIn();
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Register' }));
    await screen.findByText('Device registered.');

    expect(signOutCount(requests)).toBe(1);
  });

  it('goes to the home page after registering', async () => {
    await openSignedIn();
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Register' }));

    fireEvent.click(await screen.findByRole('button', { name: 'Continue' }));

    expect(await screen.findByText('Home page')).toBeDefined();
  });

  it('signs out and returns to sign-in when an unregistered device cancels', async () => {
    const requests = await openSignedIn();
    await screen.findByLabelText('Device name');

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    await screen.findByLabelText('Administrator account');

    expect(signOutCount(requests)).toBe(1);
  });

  it('goes to the home page when a registered device cancels', async () => {
    await openSignedIn({ registered: true, device: { name: 'Lab terminal', version: 2 } });
    await screen.findByText('This device is registered as Lab terminal.');

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));

    expect(await screen.findByText('Home page')).toBeDefined();
  });

  it('shows the networks a registered device already has', async () => {
    await openSignedIn({
      registered: true,
      device: { name: 'Lab terminal', version: 2 },
      networks: [
        { networkId: 'n-default', name: 'Public Net', theme: 'blue', isDefault: true },
        { networkId: 'n-alpha', name: 'Alpha Group', theme: 'red', isSelected: true },
      ],
    });
    await screen.findByText('This device is registered as Lab terminal.');

    expect(networkButtons().map((button) => button.getAttribute('aria-pressed'))).toEqual([
      'false',
      'true',
    ]);
  });

  it('saves a registered device with its version and networks', async () => {
    const requests = await openSignedIn({
      registered: true,
      device: { name: 'Lab terminal', version: 2 },
    });
    await screen.findByText('This device is registered as Lab terminal.');

    fireEvent.click(screen.getByRole('button', { name: 'Alpha Group' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    await screen.findByText('Networks saved.');

    expect(requests.find((request) => request.method === 'PUT')?.body).toEqual({
      version: 2,
      networkIds: ['n-default', 'n-alpha'],
    });
  });

  it('shows the server error message', async () => {
    await openSignedIn({ submitError: { status: 409, code: 'errors.deviceNameAlreadyUsed' } });
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Register' }));

    expect(
      await screen.findByText('Another registered device already has this name.'),
    ).toBeDefined();
  });

  it('reloads the registration after a concurrent change and keeps the selection', async () => {
    const requests = await openSignedIn({
      registered: true,
      device: { name: 'Lab terminal', version: 2 },
      submitError: { status: 409, code: 'errors.concurrentChange' },
    });
    await screen.findByText('This device is registered as Lab terminal.');
    fireEvent.click(screen.getByRole('button', { name: 'Alpha Group' }));

    fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    await screen.findByText(
      'Someone saved a related change at the same time. Your input is kept: save again.',
    );

    await waitFor(() =>
      expect({
        reloads: requests.filter(
          (request) => request.path === '/api/v1/device/registration' && request.method === 'GET',
        ).length,
        pressed: networkButtons().map((button) => button.getAttribute('aria-pressed')),
      }).toEqual({ reloads: 2, pressed: ['true', 'true', 'false'] }),
    );
  });

  it('says when the registration was removed', async () => {
    await openSignedIn({
      registered: true,
      device: { name: 'Lab terminal', version: 2 },
      submitError: { status: 404, code: 'errors.deviceRegistrationRemoved' },
    });
    await screen.findByText('This device is registered as Lab terminal.');

    fireEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(
      await screen.findByText("This device's registration was removed. Register it again."),
    ).toBeDefined();
  });

  it('signs out a sign-in that finishes after Cancel', async () => {
    let release = () => {};
    const requests = stubDeviceServer({
      signInHeld: new Promise((resolve) => (release = resolve)),
    });
    renderPage();
    await signInAsync();

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    release();

    await waitFor(() => expect(signOutCount(requests)).toBe(1));
  });

  it('stays on the sign-in when a sign-in finishes after Cancel', async () => {
    let release = () => {};
    const requests = stubDeviceServer({
      signInHeld: new Promise((resolve) => (release = resolve)),
    });
    renderPage();
    await signInAsync();
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    release();
    await waitFor(() => expect(signOutCount(requests)).toBe(1));

    expect(screen.queryByLabelText('Device name')).toBeNull();
  });

  it('signs out a sign-in that finishes after the screen is left', async () => {
    let release = () => {};
    const requests = stubDeviceServer({
      signInHeld: new Promise((resolve) => (release = resolve)),
    });
    renderPage();
    await signInAsync();

    cleanup();
    release();

    await waitFor(() => expect(signOutCount(requests)).toBe(1));
  });

  it('signs out when the screen is left', async () => {
    const requests = await openSignedIn();
    await screen.findByLabelText('Device name');

    cleanup();

    await waitFor(() => expect(signOutCount(requests)).toBe(1));
  });
});
