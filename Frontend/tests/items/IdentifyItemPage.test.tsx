import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { itemQrCode, sampleQrCode } from '../../stories/fakeApi/fakeDatapads';
import {
  fakeItems,
  itemIdentificationFeature,
  itemPrintedCode,
  sampleItem,
  type FakeItem,
  type FakeItems,
} from '../../stories/fakeApi/fakeItems';
import type { RecordedRequest } from '../device/deviceTestServer';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  submitCode,
  typeCode,
  typingWords,
  unknownQrCode,
  type TestLocale,
} from '../identification/cardPage';
import { camera, nothingYet } from '../scanning/fakeCamera';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const scanButton = { en: 'Scan item card', it: "Scansiona cartellino dell'oggetto" } as const;

interface World {
  readonly items: FakeItems;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  item: Partial<FakeItem> = {},
  {
    locale = 'en',
    page = 'identify-item',
    items = fakeItems({ stored: [sampleItem(item)] }),
    hasFeature = true,
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly items?: FakeItems;
    readonly hasFeature?: boolean;
  } = {},
): World {
  const features = hasFeature ? [itemIdentificationFeature] : [];
  return { items, requests: openPlayerPage({ locale, page, features, server: { items } }) };
}

function scan(code: string, locale: TestLocale = 'en') {
  return scanWith(scanButton[locale], code);
}

async function identified(item: Partial<FakeItem> = {}, locale: TestLocale = 'en') {
  openPage(item, { locale });
  await scan(itemQrCode, locale);
  await screen.findByRole('heading', { name: item.name ?? 'Medkit' });
}

describe('Identify item page (WEBFORM-19)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    vi.unstubAllEnvs();
  });

  it.each([
    [
      'en',
      [
        ['Type', 'Tool'],
        ['Description', 'Heavy'],
        ['Effect', 'Heals'],
        ['Charges', '12,500'],
        ['Expires on', '5/1/2027'],
      ],
    ],
    [
      'it',
      [
        ['Tipo', 'Tool'],
        ['Descrizione', 'Heavy'],
        ['Effetto', 'Heals'],
        ['Cariche', '12.500'],
        ['Scade il', '01/05/2027'],
      ],
    ],
  ] as const)('shows the scanned item in %s', async (locale, expected) => {
    await identified({ description: 'Heavy', effect: 'Heals', charges: 12500 }, locale);

    expect(facts()).toEqual(expected);
  });

  it('shows the day the item expires, also west of Greenwich', async () => {
    vi.stubEnv('TZ', 'America/New_York');
    await identified({ expiresOn: '2027-05-01' });

    expect(facts()).toContainEqual(['Expires on', '5/1/2027']);
  });

  it('leaves out what the item does not have', async () => {
    await identified({
      description: undefined,
      effect: undefined,
      charges: undefined,
      expiresOn: undefined,
    });

    expect(facts()).toEqual([['Type', 'Tool']]);
  });

  it('shows an item without charges left', async () => {
    await identified({ charges: 0 });

    expect(facts()).toContainEqual(['Charges', '0']);
  });

  it('shows markup in a text as text', async () => {
    await identified({ description: '<b id="planted">Bold</b>' });

    expect(document.querySelector('#planted')).toBeNull();
  });

  describe('printed code', () => {
    it.each(['en', 'it'] as const)('identifies the item when typed in %s', async (locale) => {
      openPage({}, { locale });
      await typeCode(itemPrintedCode, locale);

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });

    it('can be typed in small letters without hyphens', async () => {
      openPage();
      await typeCode(itemPrintedCode.toLowerCase().replaceAll('-', ''));

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });

    it('can be a QR code from a scanner that works as a keyboard', async () => {
      openPage();
      await typeCode(itemQrCode);

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });

    it('stays readable', async () => {
      openPage();
      await press(typingWords.en.type);

      expect(await screen.findByLabelText(typingWords.en.field)).toHaveProperty('type', 'text');
    });

    it('cannot be sent while the field is empty', async () => {
      openPage();
      await press(typingWords.en.type);
      const button = await screen.findByRole('button', { name: typingWords.en.identify });

      expect(button).toHaveProperty('disabled', true);
    });

    it('can be corrected after an unknown one', async () => {
      openPage();
      await typeCode('ZZZZ-ZZZZ-ZZZZ');
      await screen.findByText('This code is not recognized.');
      await submitCode(itemPrintedCode);

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });

    it('is gone from the panel once the item is identified', async () => {
      openPage();
      await typeCode(itemPrintedCode);
      await screen.findByRole('heading', { name: 'Medkit' });

      expect(document.querySelector('input')).toBeNull();
    });
  });

  it('keeps the code out of the addresses it asks for', async () => {
    const { requests } = openPage();
    await scan(itemQrCode);
    await screen.findByRole('heading', { name: 'Medkit' });

    expect(JSON.stringify(requests.map(({ path }) => path))).not.toContain(itemQrCode);
  });

  it('moves the focus to the name of the item', async () => {
    await identified();

    await waitFor(() => expect(document.activeElement?.textContent).toContain('Medkit'));
  });

  it.each([
    ['en', 'Used up'],
    ['it', 'Esaurito'],
  ] as const)('marks in %s an item whose card is deactivated', async (locale, mark) => {
    await identified({ isCardActive: false }, locale);

    expect(screen.getByText(mark)).toBeTruthy();
  });

  it('does not mark an item whose card is active', async () => {
    await identified();

    expect(screen.queryByText('Used up')).toBeNull();
  });

  describe('picture', () => {
    it('is described by the name of the item', async () => {
      await identified();

      expect(screen.getByRole('img', { name: 'Medkit' }).getAttribute('src')).toMatch(
        /\/api\/v1\/device\/item-images\/image-medkit$/,
      );
    });

    it('is left out when the item has none', async () => {
      await identified({ imageId: undefined });

      expect(screen.queryByRole('img', { name: 'Medkit' })).toBeNull();
    });

    it('is dropped when it cannot be loaded', async () => {
      await identified();
      fireEvent.error(screen.getByRole('img', { name: 'Medkit' }));

      expect(screen.queryByRole('img', { name: 'Medkit' })).toBeNull();
    });

    it('leaves the facts in place when it cannot be loaded', async () => {
      await identified();
      fireEvent.error(screen.getByRole('img', { name: 'Medkit' }));

      expect(facts()).toHaveLength(5);
    });
  });

  describe('wrong card', () => {
    it.each([
      ['en', 'of another kind', sampleQrCode, 'This is not an item.'],
      ['it', 'of another kind', sampleQrCode, 'Questo non è un oggetto.'],
      ['en', 'unknown', unknownQrCode, 'This code is not recognized.'],
      ['it', 'unknown', unknownQrCode, 'Questo codice non è riconosciuto.'],
    ] as const)('says in %s that a card is %s', async (locale, _, code, message) => {
      openPage({}, { locale });
      await scan(code, locale);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it('does not leave the item scanned before on screen', async () => {
      await identified();
      await press('Close');
      await scan(sampleQrCode);
      await screen.findByText('This is not an item.');

      await waitFor(() => expect(screen.queryByText('Medkit')).toBeNull());
    });

    it('can be followed by another scan', async () => {
      openPage();
      await scan(sampleQrCode);
      await screen.findByText('This is not an item.');
      await scan(itemQrCode);

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });
  });

  describe('identified item', () => {
    it('opens in front of the scan panel', async () => {
      await identified();

      expect(
        within(screen.getByRole('dialog', { name: 'Identify item' })).getByRole('heading', {
          name: 'Medkit',
        }),
      ).toBeTruthy();
    });

    it('leaves the scan button on the panel behind it', async () => {
      await identified();

      expect(screen.getByText(scanButton.en).closest('[role="dialog"]')).toBeNull();
    });

    it('has closed the scanner behind it', async () => {
      await identified();

      expect(screen.queryByText('Scan a QR code')).toBeNull();
    });

    it('closes with its button', async () => {
      await identified();
      await press('Close');

      await waitFor(() => expect(screen.queryByText('Medkit')).toBeNull());
    });

    it('closes with Escape', async () => {
      await identified();
      fireEvent.keyDown(document.activeElement ?? document.body, { key: 'Escape' });

      await waitFor(() => expect(screen.queryByText('Medkit')).toBeNull());
    });

    it('can be followed by the same card', async () => {
      await identified();
      await press('Close');
      await waitFor(() => expect(screen.queryByText('Medkit')).toBeNull());
      await scan(itemQrCode);

      expect(await screen.findByRole('heading', { name: 'Medkit' })).toBeTruthy();
    });
  });

  describe('keyboard focus', () => {
    it('moves to the scanner when it opens', async () => {
      openPage();
      await scan(nothingYet);

      await waitFor(() => expect(document.activeElement?.textContent).toBe('Scan a QR code'));
    });

    it('returns to the scan button when the item is closed', async () => {
      await identified();
      await press('Close');

      await waitFor(() => expect(document.activeElement?.textContent).toBe(scanButton.en));
    });

    it('moves to the code field when it opens', async () => {
      openPage();
      await press(typingWords.en.type);

      await waitFor(() =>
        expect(document.activeElement).toBe(screen.getByLabelText(typingWords.en.field)),
      );
    });

    it('returns to the typing button when an item found by its typed code is closed', async () => {
      openPage();
      await typeCode(itemPrintedCode);
      await press('Close');

      await waitFor(() => expect(document.activeElement?.textContent).toBe(typingWords.en.type));
    });

    it('stays in the code field, with the text selected, after an unknown code', async () => {
      openPage();
      await typeCode('ZZZZ-ZZZZ-ZZZZ');
      await screen.findByText('This code is not recognized.');

      await waitFor(() =>
        expect(document.activeElement).toMatchObject({ selectionStart: 0, selectionEnd: 14 }),
      );
    });

    it('returns to the scan button after a wrong card', async () => {
      openPage();
      await scan(sampleQrCode);
      await screen.findByText('This is not an item.');

      await waitFor(() => expect(document.activeElement?.textContent).toBe(scanButton.en));
    });
  });

  it('sends the player to sign in once the session has ended', async () => {
    const { items } = openPage();
    items.interrupt('POST /identifications', {
      status: 401,
      code: 'errors.characterSessionEnded',
    });
    await scan(itemQrCode);

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeTruthy();
  });

  it('can be loaded again after a failure', async () => {
    openPage(
      {},
      {
        items: fakeItems({ stored: [sampleItem()] }).interrupt('GET', {
          status: 500,
          code: 'errors.requestFailed',
        }),
      },
    );
    await press('Retry');

    expect(await screen.findByRole('button', { name: scanButton.en })).toBeTruthy();
  });

  it('is refused when the session does not offer it', async () => {
    openPage({}, { hasFeature: false });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    fireEvent.click(await screen.findByRole('link', { name: 'Identify item' }));

    expect(await screen.findByRole('button', { name: scanButton.en })).toBeTruthy();
  });
});
