import { act, cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  FakeMedicalAnalyses,
  healthyPatient,
  medicalAnalysisFeature,
  sickPatient,
  type FakeMedicalAnalysesOptions,
} from '../../stories/fakeApi/fakeMedicalAnalyses';
import type { RecordedRequest } from '../device/deviceTestServer';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  unknownQrCode,
  type TestLocale,
} from '../identification/cardPage';
import { camera, nothingYet } from '../scanning/fakeCamera';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const scanButton = { en: 'Scan sample', it: 'Scansiona campione' } as const;

const words = {
  en: { type: 'Type sample code', field: 'Sample code', analyse: 'Analyse' },
  it: { type: 'Digita codice campione', field: 'Codice campione', analyse: 'Analizza' },
} as const;

const stoppedText = 'This analysis was stopped. Start it again.';

interface World {
  readonly analyses: FakeMedicalAnalyses;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  options: FakeMedicalAnalysesOptions = {},
  {
    locale = 'en',
    page = 'medical-analysis',
    hasFeature = true,
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly hasFeature?: boolean;
  } = {},
): World {
  const analyses = new FakeMedicalAnalyses({ waitSeconds: 0, ...options });
  const features = hasFeature ? [medicalAnalysisFeature] : [];
  return {
    analyses,
    requests: openPlayerPage({ locale, page, features, server: { medicalAnalyses: analyses } }),
  };
}

async function submit(code: string, locale: TestLocale = 'en') {
  fireEvent.change(await screen.findByLabelText(words[locale].field), { target: { value: code } });
  await press(words[locale].analyse);
}

async function analyse(code: string, locale: TestLocale = 'en') {
  await press(words[locale].type);
  await submit(code, locale);
}

async function startWaiting(code = 'XK42') {
  await analyse(code);
  await screen.findByText('Analysis in progress');
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

function sent(requests: readonly RecordedRequest[], method: string) {
  return requests.filter((request) => request.method === method && /analyses/.test(request.path));
}

function requestIds(requests: readonly RecordedRequest[]) {
  return sent(requests, 'POST').map(({ body }) => (body as { requestId: string }).requestId);
}

describe('Medical analysis page (WEBFORM-06, WEBFORM-07)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
    vi.useFakeTimers({ shouldAdvanceTime: true });
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it.each([
    ['en', 'Name', 'Description'],
    ['it', 'Nome', 'Descrizione'],
  ] as const)('shows in %s the condition of a known code', async (locale, name, description) => {
    openPage({}, { locale });
    await analyse('xk42', locale);
    await screen.findByText('Red fever');

    expect(facts()).toEqual([
      [name, 'Red fever'],
      [description, 'The skin glows red.\nIt spreads by touch.'],
    ]);
  });

  it.each([
    ['en', 'Sample not recognized.'],
    ['it', 'Campione non riconosciuto.'],
  ] as const)('says in %s that a sample is not recognized', async (locale, text) => {
    openPage({}, { locale });
    await analyse('ZZ99', locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('does not show an unknown sample as an error', async () => {
    openPage();
    await analyse('ZZ99');
    await screen.findByText('Sample not recognized.');

    expect(screen.queryByRole('alert')).toBeNull();
  });

  it.each([
    ['en', 'Use 3 to 16 letters and digits for a sample code.'],
    ['it', 'Usa da 3 a 16 lettere e cifre per il codice campione.'],
  ] as const)('says in %s that a code is malformed', async (locale, text) => {
    openPage({}, { locale });
    await analyse('X4', locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    ['en', 'Too many analyses. Wait a minute and try again.'],
    ['it', 'Troppe analisi. Attendi un minuto e riprova.'],
  ] as const)('says in %s that there were too many analyses', async (locale, text) => {
    const { analyses } = openPage({}, { locale });
    analyses.interrupt('POST /analyses', { status: 429, code: 'errors.tooManyAnalysisAttempts' });
    await analyse('XK42', locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    ['en', stoppedText],
    ['it', 'Questa analisi è stata interrotta. Avviala di nuovo.'],
  ] as const)('says in %s that the analysis was stopped elsewhere', async (locale, text) => {
    const { analyses } = openPage({ waitSeconds: 5 }, { locale });
    await analyse('ZZ99', locale);
    await screen.findByRole('dialog');
    analyses.stop();
    await pass(5000);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    ['ahead of', -3_600_000],
    ['behind', 3_600_000],
  ])('asks on time when the device clock is %s the server', async (_, clockAheadMs) => {
    openPage({ waitSeconds: 30, clockAheadMs });
    await startWaiting();
    await pass(30_000);

    expect(await screen.findByText('Red fever')).toBeTruthy();
  });

  it.each([
    ['ahead of', -3_600_000],
    ['behind', 3_600_000],
  ])('does not ask early when the device clock is %s the server', async (_, clockAheadMs) => {
    const { requests } = openPage({ waitSeconds: 30, clockAheadMs });
    await startWaiting();
    await pass(25_000);

    expect(sent(requests, 'GET')).toEqual([]);
  });

  it('waits again when the server says that seconds are left', async () => {
    const { requests } = openPage({ waitSeconds: 30 });
    const now = vi.spyOn(performance, 'now');
    await startWaiting();
    const askedAt = performance.now() + 28_000;
    now.mockImplementation(() => askedAt);
    await pass(30_000);
    await waitFor(() => expect(sent(requests, 'GET')).toHaveLength(1));
    now.mockRestore();
    await pass(3000);

    expect(await screen.findByText('Red fever')).toBeTruthy();
  });

  it('stops the running analysis when the player leaves the page', async () => {
    const { requests } = openPage({ waitSeconds: 30 });
    await startWaiting();
    cleanup();

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('stops the running analysis when the player presses Stop analysis', async () => {
    const { requests } = openPage({ waitSeconds: 30 });
    await startWaiting();
    await press('Stop analysis');

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('does not stop a complete analysis when its result is closed', async () => {
    const { requests } = openPage();
    await analyse('XK42');
    await screen.findByText('Red fever');
    await press('Close');
    await waitFor(() => expect(screen.queryByText('Red fever')).toBeNull());

    expect(sent(requests, 'DELETE')).toEqual([]);
  });

  it('repeats a start whose answer was lost with the same request id', async () => {
    const { analyses, requests } = openPage();
    analyses.interrupt('POST /analyses', 'answerLost');
    await analyse('XK42');
    await screen.findByRole('alert');
    await press('Analyse');
    await screen.findByText('Red fever');

    expect(new Set(requestIds(requests)).size).toBe(1);
  });

  it('never repeats a start by itself', async () => {
    const { analyses, requests } = openPage();
    analyses.interrupt('POST /analyses', 'answerLost');
    await analyse('XK42');
    await screen.findByRole('alert');
    await pass(60_000);

    expect(sent(requests, 'POST')).toHaveLength(1);
  });

  it('gives another code a new request id after a lost answer', async () => {
    const { analyses, requests } = openPage();
    analyses.interrupt('POST /analyses', 'answerLost');
    await analyse('XK42');
    await screen.findByRole('alert');
    await submit('ZZ99');
    await screen.findByText('Sample not recognized.');

    expect(new Set(requestIds(requests)).size).toBe(2);
  });

  it('can ask again for a result that was not received', async () => {
    const { analyses } = openPage({ waitSeconds: 5 });
    analyses.interrupt('GET /analyses/:id', 'requestLost');
    await startWaiting();
    await pass(5000);
    await press('Retry');

    expect(await screen.findByText('Red fever')).toBeTruthy();
  });

  it('says that the skill is missing once the character has lost it', async () => {
    const { analyses } = openPage();
    analyses.interrupt('POST /analyses', { status: 403, code: 'errors.characterSkillRequired' });
    await analyse('XK42');

    expect(
      await screen.findByText('This character does not have the skill this needs.'),
    ).toBeTruthy();
  });

  describe('with a scanned code (WEBFORM-07)', () => {
    it('shows every condition of the character on the card', async () => {
      openPage();
      await scanWith(scanButton.en, sickPatient.qrCode);
      await screen.findByText('Void cough');

      expect(facts()).toEqual(
        sickPatient.conditions.flatMap(({ name, description }) => [
          ['Name', name],
          ['Description', description],
        ]),
      );
    });

    it.each([
      ['en', 'The subject is healthy.'],
      ['it', 'Il soggetto è sano.'],
    ] as const)('says in %s that the subject is healthy', async (locale, text) => {
      openPage({}, { locale });
      await scanWith(scanButton[locale], healthyPatient.qrCode);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it.each([
      ['en', 'This is not a blood sample.'],
      ['it', 'Questo non è un campione di sangue.'],
    ] as const)('says in %s that a code is no blood sample', async (locale, text) => {
      openPage({}, { locale });
      await scanWith(scanButton[locale], unknownQrCode);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('does not show another code as an error', async () => {
      openPage();
      await scanWith(scanButton.en, unknownQrCode);
      await screen.findByText('This is not a blood sample.');

      expect(screen.queryByRole('alert')).toBeNull();
    });

    it('takes a sample code printed as a QR code', async () => {
      openPage();
      await scanWith(scanButton.en, 'XK42');

      expect(await screen.findByText('Red fever')).toBeTruthy();
    });

    it('waits for the result of a scan', async () => {
      openPage({ waitSeconds: 30 });
      await scanWith(scanButton.en, healthyPatient.qrCode);

      expect(await screen.findByText('Analysis in progress')).toBeTruthy();
    });

    it.each([
      ['en', 'Scanner input', 'Use code'],
      ['it', 'Codice dal lettore', 'Usa il codice'],
    ] as const)(
      'takes in %s a scanner that works as a keyboard when the camera is refused',
      async (locale, field, use) => {
        openPage({}, { locale });
        await press(scanButton[locale]);
        const input = await screen.findByLabelText(field);
        await waitFor(() => expect(document.activeElement).toBe(input));
        fireEvent.change(input, { target: { value: sickPatient.qrCode } });
        await press(use);

        expect(await screen.findByText('Void cough')).toBeTruthy();
      },
    );

    it('does not leave the result before on screen', async () => {
      openPage();
      await scanWith(scanButton.en, sickPatient.qrCode);
      await screen.findByText('Void cough');
      await press('Close');
      await scanWith(scanButton.en, healthyPatient.qrCode);
      await screen.findByText('The subject is healthy.');

      expect(screen.queryByText('Void cough')).toBeNull();
    });

    it('closes the scanner when typing is chosen instead', async () => {
      openPage();
      await scanWith(scanButton.en, nothingYet);
      await screen.findByText('Scan a QR code');
      await press('Type sample code');

      await waitFor(() => expect(screen.queryByText('Scan a QR code')).toBeNull());
    });

    it('repeats a scan whose answer was lost with the same request id', async () => {
      const { analyses, requests } = openPage();
      analyses.interrupt('POST /scanned-analyses', 'answerLost');
      await scanWith(scanButton.en, healthyPatient.qrCode);
      await screen.findByRole('alert');
      await scanWith(scanButton.en, healthyPatient.qrCode);
      await screen.findByText('The subject is healthy.');

      expect(new Set(requestIds(requests)).size).toBe(1);
    });

    it('gives a typed code a new request id after the answer to its scan was lost', async () => {
      const { analyses, requests } = openPage();
      analyses.interrupt('POST /scanned-analyses', 'answerLost');
      await scanWith(scanButton.en, 'XK42');
      await screen.findByRole('alert');
      await analyse('XK42');
      await screen.findByText('Red fever');

      expect(new Set(requestIds(requests)).size).toBe(2);
    });
  });

  it('is refused when the session does not offer it', async () => {
    openPage({}, { hasFeature: false });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    fireEvent.click(await screen.findByRole('link', { name: 'Medical analysis' }));

    expect(await screen.findByRole('button', { name: 'Type sample code' })).toBeTruthy();
  });
});
