import { cleanup, fireEvent, render, screen } from '@testing-library/react';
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

function open(options: TestServerOptions = {}): RecordedRequest[] {
  const requests = stubDeviceServer(options);
  renderPage();
  return requests;
}

async function fillAndRegister(code = 'abcd-efgh', name = 'Lab terminal') {
  fireEvent.change(await screen.findByLabelText('Registration code'), { target: { value: code } });
  fireEvent.change(screen.getByLabelText('Device name'), { target: { value: name } });
  fireEvent.click(screen.getByRole('button', { name: 'Register' }));
}

function registerButton(): HTMLButtonElement {
  return screen.getByRole<HTMLButtonElement>('button', { name: 'Register' });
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

  it('asks for a registration code', async () => {
    open();

    expect(
      await screen.findByText(
        'Ask an administrator for a registration code. A code works once and lasts 10 minutes.',
      ),
    ).toBeDefined();
  });

  it('asks for the code in Italian', async () => {
    window.localStorage.setItem('scifi-larp-network.locale', 'it');
    open();

    expect(await screen.findByLabelText('Codice di registrazione')).toBeDefined();
  });

  it('does not ask for an administrator sign-in', async () => {
    open();
    await screen.findByLabelText('Registration code');

    expect(screen.queryByLabelText('Password')).toBeNull();
  });

  it('does not ask the browser to remember the code', async () => {
    open();

    expect((await screen.findByLabelText('Registration code')).getAttribute('autocomplete')).toBe(
      'off',
    );
  });

  it('keeps Register off until a code is entered', async () => {
    open();
    fireEvent.change(await screen.findByLabelText('Device name'), {
      target: { value: 'Lab terminal' },
    });

    expect(registerButton().disabled).toBe(true);
  });

  it('keeps Register off until the device has a name', async () => {
    open();
    fireEvent.change(await screen.findByLabelText('Registration code'), {
      target: { value: 'ABCD-EFGH' },
    });

    expect(registerButton().disabled).toBe(true);
  });

  it('sends the code and the name as typed', async () => {
    const requests = open();

    await fillAndRegister('abcd-efgh', 'Lab terminal');
    await screen.findByText('Device registered.');

    expect(
      requests.find(
        (request) => request.method === 'POST' && request.path === '/api/v1/device/registration',
      )?.body,
    ).toEqual({ code: 'abcd-efgh', name: 'Lab terminal' });
  });

  it('sends no administrator token', async () => {
    const requests = open();

    await fillAndRegister();
    await screen.findByText('Device registered.');

    expect(requests.filter((request) => request.authorization !== null)).toEqual([]);
  });

  it('goes to the home page after registering', async () => {
    open();
    await fillAndRegister();

    fireEvent.click(await screen.findByRole('button', { name: 'Continue' }));

    expect(await screen.findByText('Home page')).toBeDefined();
  });

  it.each([
    [
      'errors.registrationCodeUnknown',
      400,
      'This registration code is not valid. Check it and try again.',
    ],
    [
      'errors.registrationCodeUsed',
      409,
      'This registration code was already used or cancelled. Ask an administrator for a new one.',
    ],
    [
      'errors.registrationCodeExpired',
      409,
      'This registration code has expired. Ask an administrator for a new one.',
    ],
    [
      'errors.registrationCodeNetworksUnavailable',
      409,
      'The networks of this registration code were disabled. Ask an administrator for a new code.',
    ],
    [
      'errors.tooManyRegistrationAttempts',
      429,
      'Too many registration attempts from this device. Wait a minute and try again.',
    ],
    ['errors.deviceNameAlreadyUsed', 409, 'Another registered device already has this name.'],
  ])('shows the message for %s', async (code, status, message) => {
    open({ submitError: { status, code } });

    await fillAndRegister();

    expect(await screen.findByText(message)).toBeDefined();
  });

  it('keeps the code and the name after a refused registration', async () => {
    open({ submitError: { status: 409, code: 'errors.deviceNameAlreadyUsed' } });
    await fillAndRegister('ABCD-EFGH', 'Lab terminal');
    await screen.findByText('Another registered device already has this name.');

    expect([
      screen.getByLabelText<HTMLInputElement>('Registration code').value,
      screen.getByLabelText<HTMLInputElement>('Device name').value,
    ]).toEqual(['ABCD-EFGH', 'Lab terminal']);
  });

  it('shows the registered device when another tab registered it meanwhile', async () => {
    open({
      submitError: { status: 409, code: 'errors.deviceAlreadyRegistered' },
      deviceAfterSubmitError: { name: 'Bridge console' },
    });

    await fillAndRegister();

    expect(await screen.findByText('This device is registered as Bridge console.')).toBeDefined();
  });

  it('shows the name of a registered device', async () => {
    open({ device: { name: 'Lab terminal' } });

    expect(await screen.findByText('This device is registered as Lab terminal.')).toBeDefined();
  });

  it('lists the networks of a registered device in the server order', async () => {
    open({ device: { name: 'Lab terminal' } });
    await screen.findByText('This device is registered as Lab terminal.');

    expect(screen.getAllByRole('listitem').map((item) => item.textContent)).toEqual([
      'Public Net',
      'Alpha Group',
    ]);
  });

  it('fills each network of a registered device with its theme colour', async () => {
    open({ device: { name: 'Lab terminal' } });
    await screen.findByText('This device is registered as Lab terminal.');

    expect(screen.getAllByRole('listitem').map((item) => item.style.backgroundColor)).toEqual(
      ['blue', 'red'].map((theme) => {
        const probe = document.createElement('span');
        probe.style.backgroundColor = networkTheme(theme).base;
        return probe.style.backgroundColor;
      }),
    );
  });

  it('says a registered device changes networks only in the Management app', async () => {
    open({ device: { name: 'Lab terminal' } });

    expect(
      await screen.findByText(
        "Only an administrator can change this device's networks, in the Management app.",
      ),
    ).toBeDefined();
  });

  it('offers no way to edit a registered device', async () => {
    open({ device: { name: 'Lab terminal' } });
    await screen.findByText('This device is registered as Lab terminal.');

    expect(screen.getAllByRole('button').map((button) => button.textContent)).toEqual(['Continue']);
  });

  it('goes to the home page from a registered device', async () => {
    open({ device: { name: 'Lab terminal' } });

    fireEvent.click(await screen.findByRole('button', { name: 'Continue' }));

    expect(await screen.findByText('Home page')).toBeDefined();
  });

  it('shows the error when the registration cannot be read', async () => {
    open({ registrationError: { status: 503, code: 'errors.serviceUnavailable' } });

    expect(await screen.findByRole('alert')).toBeDefined();
  });
});
