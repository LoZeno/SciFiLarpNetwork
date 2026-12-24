import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import type { QrScanner } from '../../src/scanning/qrScanner';
import { sampleQrCode } from '../../stories/fakeApi/fakeDatapads';
import {
  fakeSubstances,
  sampleSubstance,
  sampleToxin,
  substanceIdentificationFeature,
  substanceQrCode,
  toxinQrCode,
  type FakeSubstance,
  type FakeSubstances,
} from '../../stories/fakeApi/fakeSubstances';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type RecordedRequest } from '../device/deviceTestServer';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';

/** What the camera reads as soon as it starts; `null` while the player refuses the camera. */
const camera = vi.hoisted((): { reads: string | null } => ({ reads: null }));

vi.mock('../../src/scanning/qrScanner', () => ({
  createBrowserQrScanner: (): QrScanner => ({
    getCameraAvailability: () => 'available',
    listCameras: async () => [],
    startCamera: async (_video, _deviceId, onDecoded) => {
      const { reads } = camera;
      if (reads === null) {
        throw new DOMException('Denied', 'NotAllowedError');
      }
      queueMicrotask(() => onDecoded(reads));
      return { stop: () => undefined };
    },
    decodeImage: async () => {
      throw new Error('No image is read in these tests');
    },
  }),
}));

const unknownQrCode = '11112222333344445555666677778888';

const words = {
  en: { scan: 'Scan substance card', field: 'Scanner input', use: 'Use code' },
  it: {
    scan: 'Scansiona cartellino della sostanza',
    field: 'Codice dal lettore',
    use: 'Usa il codice',
  },
} as const;

type TestLocale = keyof typeof words;

interface World {
  readonly substances: FakeSubstances;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  substance: Partial<FakeSubstance> = {},
  {
    locale = 'en',
    page = 'identify-substance',
    hasFeature = true,
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly hasFeature?: boolean;
  } = {},
): World {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  const substances = fakeSubstances([sampleSubstance(substance), sampleToxin()]);
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session: {
      title: null,
      name: 'Kira',
      networkCode: 'public',
      features: hasFeature ? [substanceIdentificationFeature] : [],
    },
    substances,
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
  return { substances, requests };
}

async function press(name: string) {
  const button = await screen.findByRole('button', { name });
  await waitFor(() => expect(button).toHaveProperty('disabled', false));
  fireEvent.click(button);
}

async function scan(code: string, locale: TestLocale = 'en') {
  camera.reads = code;
  await press(words[locale].scan);
}

async function identified(substance: Partial<FakeSubstance> = {}, locale: TestLocale = 'en') {
  openPage(substance, { locale });
  await scan(substanceQrCode, locale);
  await screen.findByRole('heading', { name: 'Antidote' });
}

function facts() {
  return [...document.querySelectorAll('.property-row')].map((row) => [
    row.querySelector('dt')?.textContent,
    row.querySelector('dd')?.textContent,
  ]);
}

describe('Identify substance page (WEBFORM-20)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it.each([
    [
      'en',
      [
        ['Type', 'Serum'],
        ['Role', 'Medicine'],
        ['Description', 'Clear'],
        ['Effect', 'Heals'],
        ['Use mode', 'Injection'],
        ['Efficacy', '3'],
        ['Expires on', '5/1/2027'],
      ],
    ],
    [
      'it',
      [
        ['Tipo', 'Serum'],
        ['Ruolo', 'Medicinale'],
        ['Descrizione', 'Clear'],
        ['Effetto', 'Heals'],
        ["Modo d'uso", 'Iniezione'],
        ['Efficacia', '3'],
        ['Scade il', '01/05/2027'],
      ],
    ],
  ] as const)('shows the scanned substance in %s', async (locale, expected) => {
    await identified({ description: 'Clear', effect: 'Heals' }, locale);

    expect(facts()).toEqual(expected);
  });

  it('leaves out what the substance does not have', async () => {
    await identified({
      role: 'ingredient',
      description: undefined,
      effect: undefined,
      useMode: 'inert',
      efficacy: 0,
      expiresOn: undefined,
    });

    expect(facts()).toEqual([
      ['Type', 'Serum'],
      ['Role', 'Ingredient'],
      ['Use mode', 'Inert'],
      ['Efficacy', '0'],
    ]);
  });

  it('shows the picture of the substance', async () => {
    await identified();

    expect(screen.getByRole('img', { name: 'Antidote' }).getAttribute('src')).toMatch(
      /\/api\/v1\/device\/substance-images\/image-antidote$/,
    );
  });

  it.each(['en', 'it'] as const)(
    'identifies a code entered in the scanner field in %s',
    async (locale) => {
      openPage({}, { locale });
      await press(words[locale].scan);
      fireEvent.change(await screen.findByLabelText(words[locale].field), {
        target: { value: substanceQrCode },
      });
      await press(words[locale].use);

      expect(await screen.findByRole('heading', { name: 'Antidote' })).toBeTruthy();
    },
  );

  it('keeps the code out of the addresses it asks for', async () => {
    const { requests } = openPage();
    await scan(substanceQrCode);
    await screen.findByRole('heading', { name: 'Antidote' });

    expect(JSON.stringify(requests.map(({ path }) => path))).not.toContain(substanceQrCode);
  });

  it.each([
    ['en', 'Used up'],
    ['it', 'Esaurita'],
  ] as const)('marks in %s a substance whose card is deactivated', async (locale, mark) => {
    await identified({ isCardActive: false }, locale);

    expect(screen.getByText(mark)).toBeTruthy();
  });

  it.each([
    ['en', 'cannot be read', toxinQrCode, "You can't identify this substance."],
    ['it', 'cannot be read', toxinQrCode, 'Non puoi identificare questa sostanza.'],
    ['en', 'is of another kind', sampleQrCode, 'This is not a substance.'],
    ['it', 'is of another kind', sampleQrCode, 'Questa non è una sostanza.'],
    ['en', 'is unknown', unknownQrCode, 'This code is not recognized.'],
    ['it', 'is unknown', unknownQrCode, 'Questo codice non è riconosciuto.'],
  ] as const)('says in %s that a card %s', async (locale, _, code, message) => {
    openPage({}, { locale });
    await scan(code, locale);

    expect(await screen.findByText(message)).toBeTruthy();
  });

  it('opens the substance in front of the scan panel', async () => {
    await identified();

    expect(
      screen.getByRole('heading', { name: 'Antidote' }).closest('[role="dialog"]'),
    ).not.toBeNull();
  });

  it('does not leave the substance scanned before on screen', async () => {
    await identified();
    await press('Close');
    await scan(toxinQrCode);
    await screen.findByText("You can't identify this substance.");

    await waitFor(() => expect(screen.queryByText('Antidote')).toBeNull());
  });

  it('can scan again after a card it cannot read', async () => {
    openPage();
    await scan(toxinQrCode);
    await screen.findByText("You can't identify this substance.");
    await scan(substanceQrCode);

    expect(await screen.findByRole('heading', { name: 'Antidote' })).toBeTruthy();
  });

  it('says that the skill is missing once the character has lost it', async () => {
    const { substances } = openPage();
    substances.interrupt('POST /identifications', {
      status: 403,
      code: 'errors.characterSkillRequired',
    });
    await scan(substanceQrCode);

    expect(
      await screen.findByText('This character does not have the skill this needs.'),
    ).toBeTruthy();
  });

  it('is refused when the session does not offer it', async () => {
    openPage({}, { hasFeature: false });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    fireEvent.click(await screen.findByRole('link', { name: 'Identify substance' }));

    expect(await screen.findByRole('button', { name: words.en.scan })).toBeTruthy();
  });
});
