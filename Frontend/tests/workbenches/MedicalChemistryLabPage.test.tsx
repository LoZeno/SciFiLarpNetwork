import { cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  biochemistryLabFeature,
  blackSalt,
  FakeWorkbench,
  medicalChemistryLabFeature,
  nightRoot1,
  type FakeWorkbenchOptions,
} from '../../stories/fakeApi/fakeWorkbench';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  type TestLocale,
} from '../identification/cardPage';
import { bench, lay, make } from './benchActions';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

function openPage(
  options: FakeWorkbenchOptions = {},
  {
    locale = 'en',
    page = 'medical-chemistry-lab',
    features = [medicalChemistryLabFeature, biochemistryLabFeature],
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly features?: readonly (typeof medicalChemistryLabFeature)[];
  } = {},
) {
  return openPlayerPage({
    locale,
    page,
    features,
    server: {
      workbenches: [
        new FakeWorkbench({ waitSeconds: 0, ...options }, medicalChemistryLabFeature),
        new FakeWorkbench({ waitSeconds: 0 }, biochemistryLabFeature),
      ],
    },
  });
}

async function follow(name: string) {
  fireEvent.click(await screen.findByRole('link', { name }));
}

async function goTo(lab: string) {
  await press('Navigation');
  await follow(lab);
}

/** What every workbench shares is tested at the biochemistry lab. */
describe('Medical chemistry lab page (WEBFORM-24)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it.each([
    ['en', 'Medical chemistry lab'],
    ['it', 'Laboratorio di chimica medica'],
  ] as const)('has its name in %s', async (locale, name) => {
    openPage({}, { locale });

    expect(await screen.findByRole('heading', { name })).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    await follow('Medical chemistry lab');

    expect(await screen.findByRole('button', { name: 'Scan card' })).toBeTruthy();
  });

  it('is refused when the session offers only the other lab', async () => {
    openPage({}, { features: [biochemistryLabFeature] });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('takes a scanned card', async () => {
    openPage();
    await scanWith('Scan card', nightRoot1.code);

    expect(await screen.findByText('Night root')).toBeTruthy();
  });

  it('shows the medicine it makes', async () => {
    openPage();
    await make();
    await screen.findByText('You made: Antidote');

    expect(facts()).toContainEqual(['Role', 'Medicine']);
  });

  it('starts the attempt at its own address', async () => {
    const requests = openPage();
    await make();
    await screen.findByText('You made: Antidote');

    expect(
      requests.filter(({ path }) => path.endsWith('/attempts')).map(({ path }) => path),
    ).toEqual([`${medicalChemistryLabFeature.href}/attempts`]);
  });

  it('has a bench of its own', async () => {
    openPage();
    await lay([nightRoot1, blackSalt]);
    await goTo('Biochemistry lab');
    await screen.findByRole('heading', { name: 'Biochemistry lab' });

    expect(await screen.findByText('The bench is empty. Scan a card to begin.')).toBeTruthy();
  });

  it('keeps its cards while the player looks at the other lab', async () => {
    openPage();
    await lay([nightRoot1, blackSalt]);
    const before = bench();
    await goTo('Biochemistry lab');
    await screen.findByText('The bench is empty. Scan a card to begin.');
    await goTo('Medical chemistry lab');
    await screen.findByText('Night root');

    expect(bench()).toEqual(before);
  });
});
