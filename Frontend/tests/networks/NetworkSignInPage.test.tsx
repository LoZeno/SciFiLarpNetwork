import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import type { QrScanner } from '../../src/scanning/qrScanner';
import { stubDeviceServer, type TestNetwork } from '../device/deviceTestServer';

const scannedCode = 'K7QM-3XRP-W9TD';

/** A camera that reads the access card's code as soon as it starts. */
vi.mock('../../src/scanning/qrScanner', () => ({
  createBrowserQrScanner: (): QrScanner => ({
    getCameraAvailability: () => 'available',
    listCameras: async () => [],
    startCamera: async (_video, _deviceId, onDecoded) => {
      queueMicrotask(() => onDecoded(scannedCode));
      return { stop: () => undefined };
    },
    decodeImage: async () => scannedCode,
  }),
}));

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
const signInPath = '/api/v1/device/networks/n-alpha/sign-in';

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

async function openAlpha(options: Parameters<typeof stubDeviceServer>[0] = {}) {
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [publicNet, alphaGroup],
    ...options,
  });
  renderAt('/networks/alpha/sign-in');
  await screen.findByRole('button', { name: 'Scan access card' });
  return requests;
}

function showCodeEntry() {
  fireEvent.click(screen.getByRole('button', { name: 'Type access code' }));
}

function typeCodeAndSignIn(code: string) {
  showCodeEntry();
  fireEvent.change(screen.getByLabelText('Access code'), { target: { value: code } });
  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
}

function showPasswordEntry() {
  fireEvent.click(screen.getByRole('button', { name: 'Use username and password' }));
}

function typePasswordAndSignIn() {
  showPasswordEntry();
  fireEvent.change(screen.getByLabelText('Username'), { target: { value: 'kira' } });
  fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'stardust-7' } });
  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
}

function fieldValue(label: string) {
  return (screen.getByLabelText(label) as HTMLInputElement).value;
}

describe('Network sign-in screen', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it("shows the network's name", async () => {
    await openAlpha();

    expect(screen.getByRole('heading', { name: 'Alpha Group' })).toBeDefined();
  });

  it('offers the language choice', async () => {
    await openAlpha();

    expect(screen.queryByRole('combobox', { name: 'Language' })).not.toBeNull();
  });

  it('offers the language choice when the network is not found', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/unknown/sign-in');
    await screen.findByText('This device has no network with this address.');

    expect(screen.queryByRole('combobox', { name: 'Language' })).not.toBeNull();
  });

  it("runs the server's device check for the network", async () => {
    const requests = await openAlpha();

    expect(requests.map((request) => request.path)).toContain('/api/v1/device/networks/n-alpha');
  });

  it("ends the device's character session when it opens", async () => {
    const requests = await openAlpha();

    expect(
      requests.filter(
        (request) =>
          request.method === 'DELETE' && request.path === '/api/v1/device/character-session',
      ),
    ).toHaveLength(1);
  });

  it('signs in with a typed access code', async () => {
    const requests = await openAlpha();

    typeCodeAndSignIn('k7qm 3xrp w9td');

    await waitFor(() =>
      expect(requests.find((request) => request.path === signInPath)?.body).toEqual({
        accessCode: 'k7qm 3xrp w9td',
      }),
    );
  });

  it('offers scanning first, then typing the code, then the username and password', async () => {
    await openAlpha();

    expect(screen.getAllByRole('button').map((button) => button.textContent)).toEqual([
      'Scan access card',
      'Type access code',
      'Use username and password',
    ]);
  });

  it('hides the access code field until the player asks to type', async () => {
    await openAlpha();

    expect(screen.queryByLabelText('Access code')).toBeNull();
  });

  it('puts the cursor in the access code field when the player asks to type', async () => {
    await openAlpha();

    showCodeEntry();

    expect(document.activeElement).toBe(screen.getByLabelText('Access code'));
  });

  it('keeps Sign in disabled until a code is typed', async () => {
    await openAlpha();
    showCodeEntry();

    expect(screen.getByRole('button', { name: 'Sign in' }).hasAttribute('disabled')).toBe(true);
  });

  it('masks the access code without a password field, so shared terminals never offer to save it', async () => {
    vi.stubGlobal('CSS', { supports: () => true });
    await openAlpha();
    showCodeEntry();
    const field = screen.getByLabelText('Access code');

    expect({
      type: field.getAttribute('type'),
      masked: field.classList.contains('masked-code'),
    }).toEqual({
      type: 'text',
      masked: true,
    });
  });

  it('signs in with a username and password', async () => {
    const requests = await openAlpha();

    typePasswordAndSignIn();

    await waitFor(() =>
      expect(requests.find((request) => request.path === signInPath)?.body).toEqual({
        userName: 'kira',
        password: 'stardust-7',
      }),
    );
  });

  it('opens the character home after signing in with a password', async () => {
    await openAlpha({ session: { title: 'Captain', name: 'Kira', networkCode: 'alpha' } });

    typePasswordAndSignIn();

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('puts the cursor in the username field when the player asks for it', async () => {
    await openAlpha();

    showPasswordEntry();

    expect(document.activeElement).toBe(screen.getByLabelText('Username'));
  });

  it('closes the access code field when the player chooses the username and password', async () => {
    await openAlpha();
    showCodeEntry();

    showPasswordEntry();

    expect(screen.queryByLabelText('Access code')).toBeNull();
  });

  it.each([
    ['the access code', showCodeEntry],
    ['the username and password', showPasswordEntry],
  ])('closes the scanner when the player chooses %s', async (_name, showFields) => {
    await openAlpha();
    fireEvent.click(screen.getByRole('button', { name: 'Scan access card' }));

    showFields();

    expect(screen.queryByLabelText('QR scanner camera preview')).toBeNull();
  });

  it.each([
    ['Access code', showCodeEntry],
    ['Username', showPasswordEntry],
  ])('closes the %s field when the player chooses to scan', async (label, showFields) => {
    await openAlpha();
    showFields();

    fireEvent.click(screen.getByRole('button', { name: 'Scan access card' }));

    expect(screen.queryByLabelText(label)).toBeNull();
  });

  it('keeps Sign in disabled until both the username and the password are typed', async () => {
    await openAlpha();
    showPasswordEntry();
    fireEvent.change(screen.getByLabelText('Username'), { target: { value: 'kira' } });

    expect(screen.getByRole('button', { name: 'Sign in' }).hasAttribute('disabled')).toBe(true);
  });

  it('masks the password without a password field', async () => {
    vi.stubGlobal('CSS', { supports: () => true });
    await openAlpha();
    showPasswordEntry();

    expect(screen.getByLabelText('Password').getAttribute('type')).toBe('text');
  });

  it.each([
    ['errors.signInPasswordNotRecognised', 401],
    ['errors.signInNotActive', 403],
    ['errors.signInNotRegisteredToday', 403],
    ['errors.signInNetworkNotAllowed', 403],
    ['errors.tooManySignInAttempts', 429],
    ['errors.internalServerError', 500],
  ])('keeps the username but not the password after %s', async (code, status) => {
    await openAlpha({ signInError: { status, code } });

    typePasswordAndSignIn();
    await screen.findByRole('alert');

    expect([fieldValue('Username'), fieldValue('Password')]).toEqual(['kira', '']);
  });

  it('forgets the typed password when the player chooses the access code', async () => {
    await openAlpha();
    showPasswordEntry();
    fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'stardust-7' } });

    showCodeEntry();
    showPasswordEntry();

    expect(fieldValue('Password')).toBe('');
  });

  it('links to creating credentials', async () => {
    await openAlpha();

    expect(
      screen.getByRole('link', { name: 'Create sign-in credentials' }).getAttribute('href'),
    ).toBe('/networks/alpha/create-credentials');
  });

  it('does not start the camera before the player asks to scan', async () => {
    await openAlpha();

    expect(screen.queryByLabelText('QR scanner camera preview')).toBeNull();
  });

  it('signs in with a scanned access card', async () => {
    const requests = await openAlpha();

    fireEvent.click(screen.getByRole('button', { name: 'Scan access card' }));

    await waitFor(() =>
      expect(requests.find((request) => request.path === signInPath)?.body).toEqual({
        accessCode: scannedCode,
      }),
    );
  });

  it('opens the character home after signing in', async () => {
    await openAlpha({ session: { title: 'Captain', name: 'Kira', networkCode: 'alpha' } });

    typeCodeAndSignIn(scannedCode);

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('shows the refusal heading when sign-in is refused', async () => {
    await openAlpha({ signInError: { status: 401, code: 'errors.signInNotRecognised' } });

    typeCodeAndSignIn(scannedCode);

    expect(await screen.findByRole('heading', { name: 'CREDENTIALS: INVALID' })).toBeDefined();
  });

  it.each([
    ['errors.signInNotRecognised', 401, 'This access code is not recognised.'],
    ['errors.signInPasswordNotRecognised', 401, 'This username or password is not recognised.'],
    ['errors.signInNetworkNotAllowed', 403, 'This character cannot use this network.'],
    [
      'errors.signInNotRegisteredToday',
      403,
      "This character is not registered for today's game day.",
    ],
    ['errors.signInNotActive', 403, 'This character or its player is not Active.'],
  ])('gives the reason of %s under the heading', async (code, status, reason) => {
    await openAlpha({ signInError: { status, code } });

    typeCodeAndSignIn(scannedCode);

    expect((await screen.findByRole('alert')).textContent).toBe(`CREDENTIALS: INVALID${reason}`);
  });

  it('shows other sign-in errors without the refusal heading', async () => {
    await openAlpha({ signInError: { status: 429, code: 'errors.tooManySignInAttempts' } });

    typeCodeAndSignIn(scannedCode);

    expect((await screen.findByRole('alert')).textContent).toBe(
      'ErrorToo many sign-in attempts from this device. Wait a minute and try again.',
    );
  });

  it('clears the typed code after a refusal', async () => {
    await openAlpha({ signInError: { status: 401, code: 'errors.signInNotRecognised' } });

    typeCodeAndSignIn(scannedCode);
    await screen.findByRole('alert');

    expect((screen.getByLabelText('Access code') as HTMLInputElement).value).toBe('');
  });

  it('shows the refusal in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      signInError: { status: 403, code: 'errors.signInNotActive' },
    });
    renderAt('/networks/alpha/sign-in');
    fireEvent.click(await screen.findByRole('button', { name: 'Digita codice di accesso' }));
    fireEvent.change(screen.getByLabelText('Codice di accesso'), {
      target: { value: scannedCode },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Accedi' }));

    expect((await screen.findByRole('alert')).textContent).toBe(
      'CREDENZIALI: NON VALIDEQuesto personaggio o il suo giocatore non è attivo.',
    );
  });

  it('sends a device unregistered meanwhile to the registration screen', async () => {
    await openAlpha({ signInError: { status: 403, code: 'errors.deviceNotRegistered' } });

    typeCodeAndSignIn(scannedCode);

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('says the session has ended when the character home finds none', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/home');

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });

  it('says nothing about an ended session when opened directly', async () => {
    await openAlpha();

    expect(screen.queryByText('Your session has ended. Sign in again.')).toBeNull();
  });

  it("says a network not on the device's list is not found", async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/beta/sign-in');

    expect(await screen.findByRole('heading', { name: 'Network not found' })).toBeDefined();
  });

  it('links an unknown address back to network selection', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup] });
    renderAt('/networks/beta/sign-in');

    expect(
      (await screen.findByRole('link', { name: 'Choose another network' })).getAttribute('href'),
    ).toBe('/networks');
  });

  it('shows the refusal when the server refuses a listed network', async () => {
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

  it('offers no Retry when the device cannot open the network', async () => {
    stubDeviceServer({
      registered: true,
      deviceNetworks: [publicNet, alphaGroup],
      openNetworkError: { status: 403, code: 'errors.deviceNetworkNotAllowed' },
    });
    renderAt('/networks/alpha/sign-in');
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

    expect(await screen.findByRole('button', { name: 'Scan access card' })).toBeDefined();
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });
    renderAt('/networks/alpha/sign-in');

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('links back to network selection on a device with several networks', async () => {
    await openAlpha();

    expect(screen.getByRole('link', { name: 'Choose another network' }).getAttribute('href')).toBe(
      '/networks',
    );
  });

  it('offers no other network on a single-network device', async () => {
    stubDeviceServer({ registered: true, deviceNetworks: [alphaGroup] });
    renderAt('/networks/alpha/sign-in');
    await screen.findByRole('button', { name: 'Scan access card' });

    expect(screen.queryByRole('link', { name: 'Choose another network' })).toBeNull();
  });

  it('shows the uploaded background image', async () => {
    await openAlpha({
      deviceNetworks: [
        publicNet,
        { ...alphaGroup, backgroundImageUrl: '/api/v1/device/networks/n-alpha/background-image' },
      ],
    });

    expect(screen.getByTestId('network-background').style.backgroundImage).toBe(
      'url("/api/v1/device/networks/n-alpha/background-image")',
    );
  });

  it("shows the theme's background when there is no uploaded image", async () => {
    await openAlpha();

    expect(screen.getByTestId('network-background').style.backgroundImage).toMatch(/red\.svg/);
  });

  it('offers scanning in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    stubDeviceServer({ registered: true, deviceNetworks: [publicNet, alphaGroup] });
    renderAt('/networks/alpha/sign-in');

    expect(
      await screen.findByRole('button', { name: 'Scansiona tessera di accesso' }),
    ).toBeDefined();
  });
});
