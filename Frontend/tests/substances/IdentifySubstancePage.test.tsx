import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sampleQrCode } from '../../stories/fakeApi/fakeDatapads';
import {
  fakeSubstances,
  sampleSubstance,
  sampleToxin,
  substanceIdentificationFeature,
  substancePrintedCode,
  substanceQrCode,
  toxinPrintedCode,
  toxinQrCode,
  toxinRoles,
  type FakeSubstance,
  type FakeSubstances,
} from '../../stories/fakeApi/fakeSubstances';
import type { RecordedRequest } from '../device/deviceTestServer';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  typeCode,
  unknownQrCode,
  type TestLocale,
} from '../identification/cardPage';
import { camera } from '../scanning/fakeCamera';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const scanButton = {
  en: 'Scan substance card',
  it: 'Scansiona cartellino della sostanza',
} as const;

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
    readableRoles,
    waitSeconds = 0,
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly hasFeature?: boolean;
    readonly readableRoles?: readonly FakeSubstance['role'][];
    readonly waitSeconds?: number;
  } = {},
): World {
  const substances = fakeSubstances(
    { stored: [sampleSubstance(substance), sampleToxin()], waitSeconds },
    readableRoles,
  );
  const features = hasFeature ? [substanceIdentificationFeature] : [];
  return {
    substances,
    requests: openPlayerPage({ locale, page, features, server: { substances } }),
  };
}

function scan(code: string, locale: TestLocale = 'en') {
  return scanWith(scanButton[locale], code);
}

async function identified(substance: Partial<FakeSubstance> = {}, locale: TestLocale = 'en') {
  openPage(substance, { locale });
  await scan(substanceQrCode, locale);
  await screen.findByRole('heading', { name: 'Antidote' });
}

describe('Identify substance page (WEBFORM-20, WEBFORM-21)', () => {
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

  it.each([
    ['en', 'toxin', 'Toxin'],
    ['it', 'toxin', 'Tossina'],
    ['en', 'drug', 'Drug'],
    ['it', 'drug', 'Droga'],
  ] as const)('shows in %s the role of a %s it can read', async (locale, role, name) => {
    openPage({ role }, { locale, readableRoles: toxinRoles });
    await scan(substanceQrCode, locale);

    expect(await screen.findByText(name)).toBeTruthy();
  });

  it('refuses a medicine when it reads only toxins', async () => {
    openPage({}, { readableRoles: toxinRoles });
    await scan(substanceQrCode);

    expect(await screen.findByText("You can't identify this substance.")).toBeTruthy();
  });

  it('shows the picture of the substance', async () => {
    await identified();

    expect(screen.getByRole('img', { name: 'Antidote' }).getAttribute('src')).toMatch(
      /\/api\/v1\/device\/substance-images\/image-antidote$/,
    );
  });

  it.each(['en', 'it'] as const)('identifies a printed code typed in %s', async (locale) => {
    openPage({}, { locale });
    await typeCode(substancePrintedCode, locale);

    expect(await screen.findByRole('heading', { name: 'Antidote' })).toBeTruthy();
  });

  it('refuses the printed code of a card it cannot read', async () => {
    openPage();
    await typeCode(toxinPrintedCode);

    expect(await screen.findByText("You can't identify this substance.")).toBeTruthy();
  });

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

    expect(await screen.findByRole('button', { name: scanButton.en })).toBeTruthy();
  });
});
