import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { expect } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type RecordedRequest } from '../device/deviceTestServer';
import { camera } from '../scanning/fakeCamera';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';

type DeviceServer = NonNullable<Parameters<typeof stubDeviceServer>[0]>;

type SessionFeatures = NonNullable<NonNullable<DeviceServer['session']>['features']>;

export type TestLocale = 'en' | 'it';

/** The QR code of no card. */
export const unknownQrCode = '11112222333344445555666677778888';

export const typingWords = {
  en: { type: 'Type code', field: 'Code', identify: 'Identify' },
  it: { type: 'Digita codice', field: 'Codice', identify: 'Identifica' },
} as const;

/** Opens a page of Kira, signed in to the public network. */
export function openPlayerPage({
  locale,
  page,
  features,
  server,
}: {
  readonly locale: TestLocale;
  /** The last part of the page's address. */
  readonly page: string;
  readonly features: SessionFeatures;
  readonly server: DeviceServer;
}): readonly RecordedRequest[] {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session: { title: null, name: 'Kira', networkCode: 'public', features },
    ...server,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={[`/networks/public/${page}`]}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  return requests;
}

export async function press(name: string) {
  const button = await screen.findByRole('button', { name });
  await waitFor(() => expect(button).toHaveProperty('disabled', false));
  fireEvent.click(button);
}

/** Presses the scan button while the camera sees `code`. */
export async function scanWith(button: string, code: string) {
  camera.reads = code;
  await press(button);
}

/** Types a card's code into the field, which must be open. */
export async function submitCode(code: string, locale: TestLocale = 'en') {
  fireEvent.change(await screen.findByLabelText(typingWords[locale].field), {
    target: { value: code },
  });
  await press(typingWords[locale].identify);
}

export async function typeCode(code: string, locale: TestLocale = 'en') {
  await press(typingWords[locale].type);
  await submitCode(code, locale);
}

/** The name and value of every fact on the card. */
export function facts() {
  return [...document.querySelectorAll('.property-row')].map((row) => [
    row.querySelector('dt')?.textContent,
    row.querySelector('dd')?.textContent,
  ]);
}
