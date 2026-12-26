import { cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sampleItem } from '../../stories/fakeApi/fakeItems';
import {
  biochemistryLabFeature,
  copperWire1,
  FakeWorkbench,
  powerCell,
  technicalWorkbenchFeature,
  type FakeWorkbenchOptions,
} from '../../stories/fakeApi/fakeWorkbench';
import { facts, openPlayerPage, scanWith, type TestLocale } from '../identification/cardPage';
import { make } from './benchActions';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

function openPage(
  options: FakeWorkbenchOptions = {},
  {
    locale = 'en',
    page = 'technical-workbench',
    features = [technicalWorkbenchFeature],
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly features?: readonly (typeof technicalWorkbenchFeature)[];
  } = {},
) {
  return openPlayerPage({
    locale,
    page,
    features,
    server: {
      workbenches: [new FakeWorkbench({ waitSeconds: 0, ...options }, technicalWorkbenchFeature)],
    },
  });
}

const mix = [copperWire1, powerCell];

/** What every workbench shares is tested at the biochemistry lab. */
describe('Technical workbench page (WEBFORM-25)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it.each([
    ['en', 'Technical workbench'],
    ['it', 'Banco tecnico'],
  ] as const)('has its name in %s', async (locale, name) => {
    openPage({}, { locale });

    expect(await screen.findByRole('heading', { name })).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    fireEvent.click(await screen.findByRole('link', { name: 'Technical workbench' }));

    expect(await screen.findByRole('button', { name: 'Scan card' })).toBeTruthy();
  });

  it('is refused when the session offers only a lab', async () => {
    openPage({}, { features: [biochemistryLabFeature] });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('takes a scanned item card', async () => {
    openPage();
    await scanWith('Scan card', copperWire1.code);

    expect(await screen.findByText('Copper wire')).toBeTruthy();
  });

  it.each([
    [
      'en',
      'You made: Medkit',
      [
        ['Name', 'Medkit'],
        ['Type', 'Tool'],
        ['Description', 'A small kit.\nIt smells of mint.'],
        ['Effect', 'Heals two wounds.'],
        ['Charges', '3'],
        ['Expires on', '5/1/2027'],
      ],
    ],
    [
      'it',
      'Hai creato: Medkit',
      [
        ['Nome', 'Medkit'],
        ['Tipo', 'Tool'],
        ['Descrizione', 'A small kit.\nIt smells of mint.'],
        ['Effetto', 'Heals two wounds.'],
        ['Cariche', '3'],
        ['Scade il', '01/05/2027'],
      ],
    ],
  ] as const)('shows the item it makes in %s', async (locale, made, shown) => {
    openPage({}, { locale });
    await make(mix, locale);
    await screen.findByText(made);

    expect(facts()).toEqual(shown);
  });

  it('shows the picture of the item', async () => {
    openPage();
    await make(mix);
    await screen.findByText('You made: Medkit');

    expect(await screen.findByRole('img', { name: 'Medkit' })).toBeTruthy();
  });

  it('leaves out what the item does not have', async () => {
    openPage({
      product: sampleItem({
        description: undefined,
        effect: undefined,
        charges: undefined,
        expiresOn: undefined,
        imageId: undefined,
      }),
    });
    await make(mix);
    await screen.findByText('You made: Medkit');

    expect(facts()).toEqual([
      ['Name', 'Medkit'],
      ['Type', 'Tool'],
    ]);
  });

  it('starts the attempt at its own address', async () => {
    const requests = openPage();
    await make(mix);
    await screen.findByText('You made: Medkit');

    expect(
      requests.filter(({ path }) => path.endsWith('/attempts')).map(({ path }) => path),
    ).toEqual([`${technicalWorkbenchFeature.href}/attempts`]);
  });
});
