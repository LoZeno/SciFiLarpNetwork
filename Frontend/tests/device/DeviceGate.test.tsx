import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sirenMediaType } from '../../src/api/siren';
import { DeviceGate } from '../../src/device/DeviceGate';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { stubDeviceServer } from './deviceTestServer';

function renderGate() {
  return render(
    <LocaleProvider>
      <MemoryRouter initialEntries={['/']}>
        <Routes>
          <Route path="/device-registration" element={<p>Registration screen</p>} />
          <Route
            path="*"
            element={
              <DeviceGate>
                <p>Player page</p>
              </DeviceGate>
            }
          />
        </Routes>
      </MemoryRouter>
    </LocaleProvider>,
  );
}

describe('Device gate', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('sends an unregistered device to the registration screen', async () => {
    stubDeviceServer({ registered: false });

    renderGate();

    expect(await screen.findByText('Registration screen')).toBeDefined();
  });

  it('shows the player page on a registered device', async () => {
    stubDeviceServer({ registered: true });

    renderGate();

    expect(await screen.findByText('Player page')).toBeDefined();
  });

  it('shows the player page when the device check fails for another reason', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>(
        async () =>
          new Response(JSON.stringify({ properties: { code: 'errors.serviceUnavailable' } }), {
            status: 503,
            headers: { 'Content-Type': sirenMediaType },
          }),
      ),
    );

    renderGate();

    expect(await screen.findByText('Player page')).toBeDefined();
  });

  it('shows a loading state while it checks the device', () => {
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>(() => new Promise<Response>(() => undefined)),
    );

    renderGate();

    expect(screen.getByRole('status').textContent).toBe('Loading…');
  });
});
