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

const alphaGroup: TestNetwork = {
  networkId: 'n-alpha',
  code: 'alpha',
  name: 'Alpha Group',
  theme: 'red',
};
const credentialsPath = '/api/v1/device/networks/n-alpha/credentials';

const typedForm = {
  'Access code': 'typed-code',
  Username: 'kira',
  Password: 'stardust-7',
  'Confirm password': 'stardust-7',
};
type FieldLabel = keyof typeof typedForm;

async function openPage(options: Parameters<typeof stubDeviceServer>[0] = {}, title?: string) {
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [alphaGroup],
    ...options,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/alpha/create-credentials']}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  await screen.findByRole('heading', { name: title ?? 'Create sign-in credentials' });
  return requests;
}

function fill(values: Partial<Record<FieldLabel, string>> = {}) {
  for (const [label, value] of Object.entries({ ...typedForm, ...values })) {
    fireEvent.change(screen.getByLabelText(label), { target: { value } });
  }
}

function createButton() {
  return screen.getByRole('button', { name: 'Create sign-in credentials' });
}

function fillAndCreate(values: Partial<Record<FieldLabel, string>> = {}) {
  fill(values);
  fireEvent.click(createButton());
}

function fieldValues() {
  return Object.keys(typedForm).map(
    (label) => (screen.getByLabelText(label) as HTMLInputElement).value,
  );
}

describe('Create sign-in credentials screen', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('always says that the credentials replace earlier ones', async () => {
    await openPage();

    expect(
      screen.getByText('If this character already has credentials, these replace them.'),
    ).toBeDefined();
  });

  it('sends the typed access code, username and password', async () => {
    const requests = await openPage();

    fillAndCreate();

    await waitFor(() =>
      expect(requests.find((request) => request.path === credentialsPath)?.body).toEqual({
        accessCode: 'typed-code',
        userName: 'kira',
        password: 'stardust-7',
      }),
    );
  });

  it('fills the access code from a scanned card', async () => {
    await openPage();

    fireEvent.click(screen.getByRole('button', { name: 'Scan access card' }));

    await waitFor(() => expect(fieldValues()[0]).toBe(scannedCode));
  });

  it('opens the character home when the character is signed in', async () => {
    await openPage({ session: { title: 'Captain', name: 'Kira', networkCode: 'alpha' } });

    fillAndCreate();

    expect(await screen.findByRole('heading', { name: 'Captain Kira' })).toBeDefined();
  });

  it('confirms the saved credentials when sign-in is refused', async () => {
    await openPage({ createdSignInRefusal: 'errors.signInNotActive' });

    fillAndCreate();

    expect(await screen.findByText('Your sign-in credentials are saved.')).toBeDefined();
  });

  it('says why sign-in is refused after saving', async () => {
    await openPage({ createdSignInRefusal: 'errors.signInNotActive' });

    fillAndCreate();

    expect((await screen.findByRole('alert')).textContent).toBe(
      'CREDENTIALS: INVALIDThis character or its player is not Active.',
    );
  });

  it.each<FieldLabel>(['Access code', 'Username', 'Password', 'Confirm password'])(
    'keeps the button disabled without %s',
    async (label) => {
      await openPage();

      fill({ [label]: '' });

      expect(createButton().hasAttribute('disabled')).toBe(true);
    },
  );

  it('refuses two different passwords', async () => {
    await openPage();

    fillAndCreate({ 'Confirm password': 'stardust-8' });

    expect((await screen.findByRole('alert')).textContent).toContain('The passwords do not match.');
  });

  it('sends nothing when the passwords differ', async () => {
    const requests = await openPage();

    fillAndCreate({ 'Confirm password': 'stardust-8' });
    await screen.findByRole('alert');

    expect(requests.some((request) => request.path === credentialsPath)).toBe(false);
  });

  it('clears both passwords when they differ', async () => {
    await openPage();

    fillAndCreate({ 'Confirm password': 'stardust-8' });
    await screen.findByRole('alert');

    expect(fieldValues()).toEqual(['typed-code', 'kira', '', '']);
  });

  it.each([
    ['errors.signInNotRecognised', ['', 'kira', 'stardust-7', 'stardust-7']],
    ['errors.invalidSignInUserName', ['typed-code', '', 'stardust-7', 'stardust-7']],
    ['errors.signInUserNameAlreadyUsed', ['typed-code', '', 'stardust-7', 'stardust-7']],
    ['errors.invalidSignInPassword', ['typed-code', 'kira', '', '']],
    ['errors.signInCredentialsNotSaved', ['typed-code', 'kira', 'stardust-7', 'stardust-7']],
  ])('clears only the field %s is about', async (code, expected) => {
    await openPage({ createCredentialsError: { status: 400, code } });

    fillAndCreate();
    await screen.findByRole('alert');

    expect(fieldValues()).toEqual(expected);
  });

  it('says that a username is already used', async () => {
    await openPage({
      createCredentialsError: { status: 409, code: 'errors.signInUserNameAlreadyUsed' },
    });

    fillAndCreate();

    expect((await screen.findByRole('alert')).textContent).toBe(
      'ErrorThis username is already used. Choose another one.',
    );
  });

  it('masks the secrets without password fields, so browsers never offer to save them', async () => {
    vi.stubGlobal('CSS', { supports: () => true });
    await openPage();

    expect(
      ['Access code', 'Password', 'Confirm password'].map((label) => {
        const field = screen.getByLabelText(label);
        return `${field.getAttribute('type')} ${field.className}`;
      }),
    ).toEqual(['text masked-code', 'text masked-code', 'text masked-code']);
  });

  it('sends a device unregistered meanwhile to the registration screen', async () => {
    await openPage({ createCredentialsError: { status: 403, code: 'errors.deviceNotRegistered' } });

    fillAndCreate();

    expect(await screen.findByRole('heading', { name: 'Register this device' })).toBeDefined();
  });

  it('links back to sign-in', async () => {
    await openPage();

    expect(screen.getByRole('link', { name: 'Back to sign in' }).getAttribute('href')).toBe(
      '/networks/alpha/sign-in',
    );
  });

  it('is shown in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    await openPage({}, 'Crea credenziali di accesso');

    expect(
      screen.getByText('Se questo personaggio ha già delle credenziali, queste le sostituiscono.'),
    ).toBeDefined();
  });
});
